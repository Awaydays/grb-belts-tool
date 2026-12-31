namespace GrbBelts;

/// <summary>Every text a player reads, each under one name: the window, the files the program writes beside it, and the names in the game. A text with something to fill in
/// is a function, and what goes in is named as the player's text names it. The lines above a text say where it is shown. Layout (the numbers and columns of a menu, the
/// numbers of steps) and what a player types (a number, yes, Enter) belong to the code that shows it. Not here: the technical reason behind a code in details.txt.</summary>
internal static class TextTable
{
    /// <summary>A path in a sentence: the window doesn't break it, it goes to the next line whole (and is printed with usual spaces).</summary>
    static string Whole(string path) => path.Replace(' ', Window.NoBreak);

    // ================= Every start =================

    // The first line of the window.
    public static string StartTitle(string version) => $"GRB Belts {version}";
    // Only when it was started with a command line it doesn't understand.
    public const string StartUsage = "Usage: grb-belts [game folder] [check | add [number of slots] | convert [download folder] | files [unpacked folder] | remove]";
    // Once the game is found: the second line, or below the questions for the game folder.
    public static string StartGameFolder(string folder) => $"Game folder: {Whole(folder)}";
    // When neither Ubisoft Connect nor Steam says where the game is, and it isn't in the program's own folder. FindAsk comes next.
    public const string FindNone = "I couldn't find your game.";
    // When there are several game folders. They are listed below it, then FindAsk comes.
    public const string FindSeveral = "You have more than one game folder:";
    // The question for the game folder, after FindNone or FindSeveral, up to three times.
    public const string FindAsk = "Paste the path of the folder that holds GRB.exe:";
    // The answer to FindAsk wasn't the game folder.
    public const string FindWrong = "That isn't the game folder. The right one has DataPC.forge and DataPC_patch_01.forge in it.";
    // At the start after a run that was cut short while it changed a file (a crash, a closed window, or StopHalf). The file has just been put back.
    public const string StartUndone = "The last run didn't finish. The file it was changing is back to how it was.";
    // Asked below the menu and below the question for a backup.
    public const string ChoiceAsk = "Your choice:";
    // After "y" at a question that asks for yes. The question comes again.
    public const string YesWhole = "Please type the whole word yes, or press Enter.";
    // The last line before the window closes.
    public const string EndClose = "Press Enter to close.";
    // Where a player gets help, in many texts of the window: as a sentence, and inside one. README.txt names the places.
    const string AskHelp = "Ask for help where you downloaded GRB Belts.", AskHelpIn = "ask for help where you downloaded GRB Belts";
    // Before the end, when a folder for a backup was given and then nothing was changed.
    public const string EndNoBackup = "Your game files weren't changed, so no backup was made.";
    // At the end, when the program stopped with a reason for details.txt, or a note has named that file.
    public static string EndDetails(string details, string folder) => $"More about this is in {details}, in the folder {folder} in your game folder. If you {AskHelpIn}, send that file along.";

    // ================= The question for a backup =================

    // At every start, before the program looks for the belts. (With the command "convert" only right before the game's files are changed; never with "check" and "files".)
    public const string BackupAsk = "Do you want a backup of your game files first? You don't need one to take the belt slots out again.";
    // Answer 1 to BackupAsk.
    public static string BackupYes(string size) => $"Yes, make one in a folder I choose (up to {size})";
    // Answer 2 to BackupAsk.
    public const string BackupMyself = $"Yes, but I'll copy {Tool}'s unpacked folder myself";
    // The answer Enter to BackupAsk.
    public const string BackupNo = "No";
    // Something else than 1, 2 or Enter was typed at BackupAsk.
    public const string BackupAgain = "Please type 1 or 2, or press Enter for no backup.";
    // After answer 1: the question for the folder.
    public const string BackupPath = "Paste the path of a folder for the backup, or press Enter for no backup:";
    // After answer 1, when there is a finished backup of both files, as large as they are now. Else BackupPath comes.
    public static string BackupHave(string folder) => $"You already have a backup in {Whole(folder)}. Press Enter to use it, or paste the path of another folder:";
    // After answer 1, when the folder is accepted.
    public const string BackupOk = "OK. The backup is made right before your files are changed.";
    // After answer 1, when the folder isn't accepted. The reason is one of the BackupReason texts, or Windows' own words.
    public static string BackupRefused(string reason) => $"That folder doesn't work: {reason}.";
    // After answer 2.
    public static string BackupCopyFolders(string folders, string folder) => $"Copy the folders {folders} to another place now. They're usually in {Whole(folder)}. Press Enter when you're done:";
    // A reason in BackupRefused: the path has no drive letter. The full stop behind a reason comes from BackupRefused or StopBackup.
    public const string BackupReasonPath = "it needs the whole path, with the drive letter in front";
    // A reason in BackupRefused.
    public const string BackupReasonGame = "it can't be in the game's folder";
    // A reason in BackupRefused.
    public static string BackupReasonThere(string file) => $"there's already a {file} in it";
    // A reason in StopBackup: the backup from before is of one file, and both are changed now.
    public static string BackupReasonLacks(string folder, string file) => $"your backup in {Whole(folder)} has no {file}. Use another folder";
    // A reason in StopBackup: the backup from before isn't of the files as they are now.
    public static string BackupReasonOlder(string folder) => $"your backup in {Whole(folder)} isn't of your game files as they are now. Use another folder";
    // A reason in StopBackup: the copy isn't the same as the file.
    public const string BackupReasonWrong = "a copied file came out wrong. The disk may be failing";
    // While a backup from before is looked at.
    public const string BackupComparing = "Comparing your backup with your game files...";
    // After BackupComparing.
    public const string BackupCurrent = "It's still up to date.";
    // While the backup is made, for each file that is about to be changed (one or two).
    public static string BackupCopying(string file, string size) => $"Copying {file} ({size})...";
    // When the backup is done.
    public const string BackupDone = "Your backup is ready. BACKUP in README.txt says how to go back to it.";
    // After BackupDone, when there is another one from before.
    public static string BackupOlder(string folder, string size) => $"You also have an older backup in {Whole(folder)} ({size}). If it's from before you added the belt slots, keep it. If not, you can delete it.";
    // At the start after a backup that was cut short. Its files are listed below it.
    public static string BackupHalf(string size, string folder) => $"An earlier backup didn't finish, so you can't use it. It takes {size}, in {Whole(folder)}:";
    // The question after BackupHalf.
    public const string BackupHalfAsk = "Type yes to delete it, or press Enter to keep it:";
    // BackupHalfAsk, answered with Enter or anything but yes.
    public const string BackupHalfKept = "OK, it stays. You can delete it yourself any time.";
    // BackupHalfAsk, answered with yes.
    public const string BackupHalfDeleted = "Deleted.";
    // BackupHalfAsk, answered with yes, but Windows refuses.
    public const string BackupHalfLocked = "Windows doesn't let me delete it. Please delete it yourself.";

    // ================= What it finds =================

    // Before the program looks into the game's files.
    public const string FoundLooking = "Looking for the belt slots...";
    // The belts are all there.
    public const string FoundWhole = "THE BELT SLOTS ARE IN PLACE.";
    // The first time, and after the belts were taken out with option 2. FoundNeverChoose follows in the same line.
    public const string FoundNever = "Your game doesn't have any belt slots yet.";
    // Behind FoundNever.
    public const string FoundNeverChoose = "Choose 1 to add them.";
    // Instead of FoundNever and FoundNeverChoose, when an older version took the belts out. FoundListMovedChoose follows in the same line.
    public const string FoundListMoved = "Your game doesn't have any belt slots, but an older version of this program left your game files in a form that can make the game crash.";
    // Behind FoundListMoved.
    public const string FoundListMovedChoose = "Choose 2 to put that right before you play.";
    // Instead of FoundNever and FoundNeverChoose, when the belts were taken out and the unpacked folder may still have them. WaitingLeft or WaitingClean follows.
    public const string FoundTakenOut = "Your game doesn't have any belt slots any more.";
    // Instead of FoundNever and FoundNeverChoose, when the unpacked folder has the belts. WaitingBack follows.
    public const string FoundOnlyFolder = "Your game doesn't have any belt slots, but your unpacked folder does.";
    // Below FoundOlder or FoundPart, when the files are in a form (left by an older version) that can make the game crash.
    public const string FoundBootLast = "Don't start the game before that. With your game files as they are now, it can crash.";
    // The belts were in the game and aren't any more. FoundGoneChoose or FoundGoneRepack follows in the same line.
    public const string FoundGone = "THE BELT SLOTS ARE GONE. A repack, another mod or a game update took them out.";
    // Behind FoundGone.
    public const string FoundGoneChoose = "Choose 1 to get them back before you play.";
    // The same, when the unpacked folder has them.
    // (In lines of its own below it.)
    public const string FoundGoneRepack = $"{RepackNotUpdated}\nIf not, {RepackTwo}. Do this before you play. After that, the belt slots should be back, because they're still in your unpacked folder. If they aren't back, start this program again and choose 1 in the menu.";
    // The parts that every text about such a repack has: here, in NeedRepack, AddDoneLostRepack, AddDoneLostCopy and CopyRepackLost. After a game update, a repack could put old files of the game back.
    const string RepackNotUpdated = $"Has the game had an update since your last repack? Then don't repack. {AskHelp}";
    const string RepackTwo = $"repack DataPC_patch_01.forge, then DataPC_Resources_patch_01.forge, with {Tool} 1.3.7 or newer";
    // Another version of this program has put the belts in, and this one makes them differently. FoundOlderChoose follows in the same line.
    public const string FoundOlder = "YOUR BELT SLOTS ARE FROM AN OLDER VERSION of this program.";
    // Behind FoundOlder.
    public const string FoundOlderChoose = "Choose 1 to bring them up to date.";
    // Only a part of the belts is there. FoundPartChoose follows in the same line.
    public const string FoundPart = "THE BELT SLOTS ARE ONLY PARTLY THERE. A repack or another mod may have changed them, or the last run didn't finish.";
    // Behind FoundPart.
    public const string FoundPartChoose = "Choose 1 to repair them before you play.";
    // Below that, when belts are there: in front of the list of slots.
    public const string FoundSlots = "Belt slots:";
    // Behind FoundSlots, when there are more than two slots. With fewer it is only the list.
    public static string FoundSlotsMany(string slots, object count) => $"{slots} ({count} in total)";
    // Below that: in front of the list of slots that hold a belt mod.
    public const string FoundMods = "Belt mods in:";
    // Behind FoundMods, when all slots are empty.
    public const string FoundNoMods = "none";
    // Below that, when slots have names of the player's: in front of them, such as "05 Wolf Belt, 07 Night Belt". The number stands there once, also when it is a part of the name.
    public const string FoundNames = "Names:";
    // Below the slots, for each slot with a problem. One of the three texts below stands behind it.
    public static string FoundSlotWrong(string slot) => $"Slot {slot}:";
    // A problem in FoundSlotWrong.
    public const string FoundUnread = "I can't read its belt mod. Ask the mod's author.";
    // A problem in FoundSlotWrong.
    public const string FoundFilesMissing = "Some files of its belt mod are missing. Install that mod again, with all its files.";
    // A problem in FoundSlotWrong.
    public const string FoundNoHolster = "Its belt mod has no place for the pistol, so your pistol may be gone while you wear it. Ask the mod's author.";
    // When the program stopped while it was looking (one of the Stop texts stands above it).
    public const string FoundTryRemove = "If that doesn't help, you can try to take the belt slots out instead. Type yes to try, or press Enter to close:";
    // Below what it found: other mods had these in the files they share with the belts, and now they're gone. ModsGoneAsk follows.
    public static string ModsGone(object count, string files, string names) => $"Something of your other mods is gone since last time: {(count is 1 ? "1 change" : $"{count} changes")} in {files} ({names}). A repack or another mod's files can do that.";
    // The same, when they can't come back, mostly because files that those mods brought are gone too: nothing to ask then.
    public static string ModsAway(object count, string files, string names) => $"Something of your other mods is gone since last time: {(count is 1 ? "1 change" : $"{count} changes")} in {files} ({names}). I can't put them back. If you didn't take those mods out yourself, install them again.";
    // Behind ModsAway, in the same line. Not with the command "check".
    public const string ModsAwayOnce = "I only tell you this once.";
    // The question below ModsGone. "back" stays as it is: the player types it.
    public const string ModsGoneAsk = "Type back, and I'll put all of this back into your game. If you took all of it out yourself, press Enter. After that, I can't put it back any more:";
    // After another answer than those two.
    public const string ModsGoneType = "Type the word back, or press Enter.";
    // After Enter.
    public const string ModsGoneFine = "All right, I won't ask about it again.";
    // After "back", when the belts have to be added or repaired first anyway.
    public const string ModsBackLater = "Choose 1 below. That puts it back together with the belt slots.";
    // Once it is written.
    public static string ModsBack(object count) => $"DONE. {ModsBackToo(count)}";
    // Behind RemoveDone, when "back" was typed and then option 2 chosen.
    public static string ModsBackToo(object count) => $"{(count is 1 ? "1 change" : $"{count} changes")} of your other mods {(count is 1 ? "is" : "are")} back in your game.";
    // Between names, when there are too many to list: behind the first ones.
    public static string NamesMore(string names, object more, string details) => $"{names} and {more} more, all listed in {details}";
    // Below what it found: the files an earlier run made for the unpacked folder have arrived there by now.
    // CopiesGone or CopiesInUse follows in the same line.
    public const string WaitingArrived = "The belt slots' files are in your unpacked folder now.";
    // Behind WaitingArrived, WaitingClean, FolderArrived and FolderClean.
    public const string CopiesGone = "I've deleted my copies in grb-belts.";
    // The same, when something has the folder open.
    public const string CopiesInUse = "My copies in grb-belts are still there, because something has their folder open. Close it, and I'll delete them the next time you start this program.";
    // The same, when some haven't arrived.
    // back: they also bring what other mods got back in the game (ModsBack).
    public static string WaitingMissing(object missing, string folder, bool back = false) => back
        ? $"The files that I made for {Whole(folder)} aren't all there yet ({missing} missing). Copy them before you repack, or the repack can take changes of your other mods or the belt slots out of your game."
        : $"The belt slots' files aren't all in {Whole(folder)} yet ({missing} missing). Copy them before you repack, or the repack takes the belt slots out of your game.";
    // The same, after the belts were taken out: the folder has none any more.
    public const string WaitingClean = "The belt slots are out of your unpacked folder now.";
    // The same, when it still has some.
    public static string WaitingLeft(string folder) => $"The belt slots are still in {Whole(folder)}. Take them out there too before you repack, or the repack brings them back.";
    // Instead of it, when the files also bring what other mods got back in the game: that may be all that's missing.
    public static string WaitingLeftBack(string folder) => $"You haven't done all the steps for {Whole(folder)} yet. Do them before you repack, or the repack can take changes of your other mods out of your game, or bring the belt slots back.";
    // The belts are all in the game, but the unpacked folder has none. Not when an earlier run's files for it are still to be copied.
    public static string WaitingNone(string folder) => $"The belt slots aren't in {Whole(folder)}. The next repack takes them out of your game. Choose 4 to get the files for that folder, and copy them before you repack.";
    // Below FoundOnlyFolder. WaitingHow follows.
    public static string WaitingBack(string folder) => $"The next repack from {Whole(folder)} puts them back into your game. Don't you want them any more? Then take them out of that folder too.";
    // Below FoundNever or FoundGone, when the unpacked folder can't be read.
    public static string WaitingUnread(string folder, string details) => $"I couldn't read {Whole(folder)}, so I can't tell if the belt slots are still in there. If they are, a repack puts them back into your game. The reason is in {details}.";
    // Instead of all these, when the folder can't be read right now.
    public static string WaitingUnknown(string folder) => $"I couldn't check {Whole(folder)}. The files for it from last time may still have to be copied. If you've unpacked the game's two .forge files again since then, don't copy those files, don't use the list of files to delete, and {AskHelpIn}.";
    // The belts are in the game again after a repack, though the player had begun to take them out, and the folder can't be compared right now.
    public static string WaitingUnsure(string folder) => $"I couldn't check if all of the belt slots' files are in {Whole(folder)}. Before you repack, choose 4 to get the files that are missing.";
    // Below WaitingMissing, WaitingLeft and WaitingBack.
    public static string WaitingHow(string file) => $"The steps are in {Whole(file)}";

    // ================= The menu =================

    // The line above the menu.
    public const string MenuAsk = "What do you want to do?";
    // Option 1, when the game has no belts.
    public const string MenuAdd = "Add belt slots";
    // Option 1, when a mod or an update has taken the belts out.
    public static string MenuAddAgain(string slots) => $"Add your belt slots again ({slots})";
    // Option 1, when the belts are from an older version.
    public const string MenuUpdate = "Bring the belt slots up to date (the belt mods in them stay)";
    // Option 1, when only a part of the belts is there.
    public const string MenuRepair = "Repair the belt slots (the belt mods in them stay)";
    // Option 1, when the belts are all there.
    public const string MenuMore = "Add more belt slots";
    // The same, when there are as many as there can be.
    public static string MenuFull(object most) => $"Add more belt slots (you have all {most})";
    // Option 2, when there is something to take out.
    public const string MenuRemove = "Take the belt slots out";
    // The same, after FoundListMoved.
    public const string MenuRight = "Put your game files right";
    // Option 2, when the game has no belts, but the unpacked folder has. Where it has none either, there is no option 2.
    public const string MenuRemoveFolder = "Take the belt slots out of your unpacked folder (they're still in it)";
    // The same, when that can't be told.
    public const string MenuRemoveFolderMaybe = "Take the belt slots out of your unpacked folder (if they're still in it)";
    // Option 2, when a repack, a mod or an update has taken the belts out, and the unpacked folder doesn't have them either.
    public const string MenuForget = "Don't put the belt slots back, and stop telling me that they're gone. This program also forgets the slots' names and how many there were. You can still add belt slots with choice 1.";
    // Option 3, always there.
    public const string MenuConvert = "Make a belt mod you downloaded ready for a slot";
    // Option 4, when the belts are all there.
    public const string MenuFiles = $"Get the belt slots' files for your unpacked folder (for players with {Tool})";
    // Option 5, when the belts are all there.
    public const string MenuRename = "Give a belt slot another name";
    // The answer Enter.
    public const string MenuClose = "Close";
    // Something else was typed.
    public const string MenuAgain = "Please type one of the numbers above, or press Enter to close.";

    // ================= Option 1: add the belts, more slots, repair, update =================

    // First thing after choosing 1, when the number of slots is asked.
    public const string AddSlot = "A slot is a place for one belt mod. An empty slot shows the game's Basic belt.";
    // After AddSlot, when the game has no belts.
    public const string AddLater = "You can add more later.";
    // After AddSlot, when there are slots already.
    public static string AddHave(string slots) => $"You have {slots}.";
    // Behind AddHave, in the same line, when there is a gap in the numbers.
    public const string AddGaps = "Missing ones in between are added too.";
    // The question, when the game has no belts.
    public static string AddHowMany(string numbers, object usual) => $"How many slots do you want, {numbers}? (Enter for {usual})";
    // The question, when there are slots already.
    public static string AddUpTo(string numbers) => $"Add slots up to which number, {numbers}? (Enter to change nothing)";
    // The answer wasn't one of these numbers. Also at the questions for a slot in options 3 and 5.
    public static string AddTypeNumber(string numbers) => $"Please type a number: {numbers}.";
    // Before the game's files are read to be changed: after the last question of options 1, 3 and 5, in option 2 once yes was typed, and after "back".
    public const string AddReading = "Reading your files...";
    // When there was nothing to add.
    public const string AddAlready = "Those belt slots are already there. Nothing was changed.";
    // When the game's files are changed.
    public const string AddDone = $"DONE. The belt slots are in your game.\nTo see them, open {GameWhere}\nBelts isn't in LOADOUT.";
    // The way to the category, in AddDone and InstallPick. README.txt has it too.
    const string GameWhere = $"CUSTOMIZE in the game, then GEAR SKINS. {GameCategory} is the last category, in the second row.";
    // Below AddDone, beside the name "Belt (standard)".
    public const string AddDoneStandard = "your belt as it was";
    // Below that, beside the names "Belt Basic, Belt Raid".
    public const string AddDoneCopies = "the game's belts with EDIT COLOR. They're ready to use.";
    // Below that, in front of AddDonePlaces.
    public static string AddDoneSlots(string slots) => $"Belt slot {slots}";
    // Beside AddDoneSlots.
    public const string AddDonePlaces = "places for belt mods";
    // After the part about the unpacked folder, so that nobody starts the program again too early, and not when that part failed: "choose 3" would stand below "choose 4" then. For slots without a belt mod: new
    // players expect to see something in them. Also in option 3, when it has added other slots besides the belt's (below NeedDone).
    public static string AddDoneEmpty(string slots, bool one) => $"Belt slot {slots} {(one ? "is empty. It only shows" : "are empty. They only show")} the game's Basic belt until you put a belt mod in {(one ? "it" : "them")} with choice 3.";
    // Below that, when a slot is empty.
    public const string AddDonePut = "Do you want to put a belt mod in a slot? Start this program again and choose 3 in the menu.\nYou need the download of the belt mod. Do this for each belt mod.";
    // Below that. New players also expect to find the belts they have in the slots.
    public const string AddDoneOthers = "Do you already have belts on other items, for example on an eye colour? They stay there.\nDo you want one of them in a slot? Then you need the download of that belt mod too.";
    // After the part about the unpacked folder, when slots had a belt mod that isn't in the game any more, and the files for that folder haven't been copied yet.
    public static string AddDoneLostCopy(string slots) => $"{AddDoneLost(slots)}\nFirst copy the files above into your unpacked folder.\n{RepackNotUpdated}\nIf not, {RepackTwo}. If they aren't back after that, install them again.";
    // The same, when the unpacked folder has the belts' files.
    public static string AddDoneLostRepack(string slots) => $"{AddDoneLost(slots)}\n{RepackNotUpdated}\nIf not, {RepackTwo}. If they aren't back after that, install them again.";
    // The same, when there is no unpacked folder.
    public static string AddDoneLostInstall(string slots) => $"{AddDoneLost(slots)} Install them again.";
    // The same, when the part about the unpacked folder has failed (FolderGivenUp or FolderFailedIn stands above it).
    public static string AddDoneLostFolder(string slots) => $"{AddDoneLost(slots)} First fix the problem with your unpacked folder that's described above. Then install these belt mods again.";
    // The beginning of these four.
    static string AddDoneLost(string slots) => $"The belt mods of these slots were already gone from your game: {slots}.";
    // After option 1 with all 99 slots.
    public static string AddFull(object most) => $"You have all {most} slots. More isn't possible.";
    // The last line of option 1, after the part about the unpacked folder.
    public const string AddDoneLater = "You can install other mods before or after the belt slots. After a new mod, a repack or a game update, start this program once before you play. It checks the belt slots and tells you how to get them back if they're gone. If you choose 1 in the menu for that, your other mods stay.";

    // ================= Right before and while the game's files are changed (options 1, 2, 3 and 5, and after "back") =================

    // Before anything is changed, when it is one of the two files. The file is listed below it.
    public const string WritePlanOne = "This changes one file of your game and nothing else:";
    // Before anything is changed. The files are listed below it.
    public static string WritePlan(object count) => $"This changes {count} files of your game and nothing else:";
    // Below that, beside the name of each file: its size.
    public static string WritePlanNow(string size) => $"{size} now";
    // Beside WritePlanNow.
    public static string WritePlanAfter(string size) => $"{size} after";
    // Below that.
    public static string WriteSpace(string size) => $"It needs {size} of free space on the game's disk while it works.";
    // Below that, when DataPC_patch_01.forge is one of the files.
    public static string WriteTwice(string file) => $"Most of it is free again at the end: I write a new {file}, check it, then delete the old one.";
    // While it works, for DataPC_Resources_patch_01.forge.
    public static string WriteChanging(string file) => $"Changing {file}...";
    // While it works, for DataPC_patch_01.forge.
    public static string WriteWhole(string file, string size) => $"Writing the new {file} ({size}). This can take a few minutes...";
    // Below that, three times, for a file of more than 4 GB.
    public static string WriteSoFar(object percent) => $"  {percent} %";

    // ================= Your unpacked folder (option 4, after options 1, 2 and 5 and after "back", and in option 3 when it changed the game's files, for a slot or for its name) =================

    // The heading of this part.
    public const string FolderTitle = "YOUR UNPACKED FOLDER";
    // This part and HOW TO COPY.txt are in very simple English, so that a translation program gets them right: short sentences, one step a line, always the same word for the same thing.
    // Below FolderTitle, for everybody.
    public const string FolderIs = $"Your unpacked folder is the folder where {Tool} puts the game's unpacked files.";
    // Instead of FolderIs, only when FolderWhere follows: the program doesn't know the folder.
    public const string FolderWhat = $"You only need this if you install mods with {Tool}. {FolderIs} Some files in your unpacked folder have to change too.";
    // In front of FolderLate, when the steps take the belts out and the folder has belt mods in slots. Also in HOW TO COPY.txt, and at a start below WaitingHow. (Without the slot, a belt mod's files show no belt in the game:
    // so the slots have to go in again first.)
    public static string FolderTakes(string slots, bool one) => one
        ? $"These steps also take the belt mod in slot {slots} out of your unpacked folder.\nDo you still want this belt mod? Then make sure you have its download before you do the steps.\nAfter the steps, start GRB Belts again, choose 1 to add the belt slots, and install the belt mod again."
        : $"These steps also take the belt mods in slots {slots} out of your unpacked folder.\nDo you still want these belt mods? Then make sure you have their downloads before you do the steps.\nAfter the steps, start GRB Belts again, choose 1 to add the belt slots, and install the belt mods again.";
    // Instead of FolderTakes, when the program can't read the game's own belts (StopGameBelts), so it can't tell which slots are empty. (Nothing about choice 1: a start stops before the menu then.)
    public static string FolderTakesMaybe(string slots, bool one) => one
        ? $"These steps also take out everything that's in slot {slots} in your unpacked folder.\nHave you put a belt mod into this slot, and do you still want it? Then make sure you have its download before you do the steps."
        : $"These steps also take out everything that's in these slots in your unpacked folder: {slots}.\nHave you put belt mods into these slots, and do you still want them? Then make sure you have their downloads before you do the steps.";
    // In front of the steps: they replace files. CopyNames follows in the next line, when there are files to copy.
    public const string FolderLate = "Do these steps now, before you install or change another mod. If you install or change another mod first, you can lose the changes of that mod.";
    // Below the steps: how things are, and what the steps are for. "The next repack takes the belt slots out" beside "You don't have to repack" had confused players. Also in HOW TO COPY.txt.
    // The first of each pair is left out when a repack has to bring belt mods back: AddDoneLostCopy or CopyRepackLost says so then.
    public const string FolderPlay = "The belt slots are already in your game, so you can play now. You don't have to repack.";
    public const string FolderStay = $"{FolderSure} the belt slots stay in your game.";
    // The same in option 3, where the belt's own files have to go in next, with a repack; FolderStayBeltName when the slot got a new name. Also in option 4, and where another mod's files need a repack.
    public const string FolderPlayBelt = "The belt slots are already in your game, so you don't have to repack for this.";
    public const string FolderStayBelt = "These steps make sure that the belt slots stay in your game at the next repack.", FolderStayBeltName = "These steps make sure that the belt slots and your slot's new name stay in your game at the next repack.";
    // The same, after a slot got a new name with option 5.
    public const string FolderPlayName = "The belt slots and your slot's new name are already in your game, so you can play now. You don't have to repack.";
    public const string FolderStayName = $"{FolderSure} the belt slots and your slot's new name stay in your game.";
    // The same, after other mods' changes came back (ModsBack).
    public const string FolderPlayBack = "The changes of your other mods are already back in your game, so you can play now. You don't have to repack.";
    public const string FolderStayBack = $"{FolderSure} these changes and the belt slots stay in your game.";
    // The same, after the belts were taken out (option 2).
    public const string FolderPlayOut = "The belt slots are already out of your game, so you can play now. You don't have to repack.";
    // Instead of FolderPlayOut, when something else has taken the belts out of the game: nobody has told the player RemoveFirst then, and a saved outfit may still have a belt that is gone. Also after a new start.
    public const string FolderGoneOut = "The belt slots are already out of your game. You don't have to repack.";
    // FolderStayOutBack: the files also bring what other mods got back in the game.
    public const string FolderStayOut = $"{FolderSure} the belt slots don't come back.", FolderStayOutBack = $"{FolderSure} the changes of your other mods stay in your game and the belt slots don't come back.";
    const string FolderSure = "These steps make sure that when you install another mod and repack later,";
    // The question for the folder, when it isn't in its usual place and the program doesn't remember another one from an earlier run.
    public const string FolderWhere = "Paste the path of your unpacked folder, then press Enter. Your unpacked folder is usually called Extracted. These two folders are in it: DataPC_patch_01.forge and DataPC_Resources_patch_01.forge. If you don't have an unpacked folder, press Enter without a path:";
    // The same question in option 4, when the program has found the folder.
    public static string FolderRight(string folder) => $"Your unpacked folder is {Whole(folder)}. Press Enter if that's right, or paste another path:";
    // The path wasn't right. The question comes three times in all.
    public static string FolderWrong(string folder) => $"There's no folder DataPC_patch_01.forge or DataPC_Resources_patch_01.forge in '{Whole(folder)}'.";
    // Enter at FolderWhere: the player has no such folder.
    public const string FolderNone = "Then you don't have to do anything here.";
    // Behind FolderNone, in the same line, when the belts are in the game.
    public const string FolderNoneLater = "If you unpack the game's files later, the belt slots are in them. If you have such a folder after all, start this program again and choose 4 in the menu.";
    // The same, when they were taken out.
    public const string FolderNoneOut = "If you have such a folder after all, start this program again and choose 2 in the menu.";
    // Three wrong paths, and the belts are in the game.
    public const string FolderGivenUp = "I couldn't make the files for that folder, so don't repack yet. Find the right path, start this program again and choose 4 in the menu.";
    // Three wrong paths, after the belts were taken out.
    public const string FolderGivenUpOut = "I couldn't make the files for that folder. Don't repack yet, or the belt slots come back. Find the right path, start this program again and choose 2 in the menu.";
    // While the folder is read.
    public const string FolderReading = "Reading your unpacked folder...";
    // Nothing to do.
    public static string FolderAlready(string folder) => $"The belt slots are in {Whole(folder)} already. There's nothing to copy.";
    // Nothing to do, after the belts were taken out.
    public static string FolderNoBelts(string folder) => $"There are no belt slots in {Whole(folder)}. You don't have to do anything.";
    // The files are written, when it is one. FolderLate follows, then the steps (CopyNames to CopyDeleteThere), then FolderPlay and FolderStay or one of the pairs below them.
    public static string FolderReadyOne(string size) => $"One file ({size}) is ready for your unpacked folder.";
    // The files are written.
    public static string FolderReady(object count, string size) => $"{count} files ({size}) are ready for your unpacked folder.";
    // The same, when there are only files to delete.
    public const string FolderReadyList = "Some files in your unpacked folder have to be deleted.";
    // Something went wrong in this part. The problem is one of the Stop texts, always without StopNothing, because the game's files are done by then. StopCode follows below.
    public static string FolderFailed(string problem) => $"That didn't work: {problem}";
    // The same, when HOW TO COPY.txt or DELETE THESE FILES.txt couldn't be written. The code is DISK.
    public const string FolderFailedFile = "That didn't work: a file couldn't be read or written.";
    // Below that.
    public static string FolderFailedAt(string folder) => $"Your unpacked folder is {Whole(folder)}.";
    // Below that, when the belts are in the game.
    public const string FolderFailedIn = "The belt slots are in your game now. First fix this problem.\nThen start this program again and choose 4 in the menu.\nIf you don't, the next repack from your unpacked folder can take the belt slots out of your game.";
    // Below that, after the belts were taken out.
    public const string FolderFailedOut = "The belt slots are out of your game now. First fix this problem.\nThen start this program again and choose 2 in the menu.\nIf you don't, the next repack from your unpacked folder can put the belt slots back into your game.";
    // The last question of this part, below the steps: two lines. HOW TO COPY.txt quotes the beginning of the first one (CopyCheck).
    public const string FolderCheck = "When you're done, press Enter. Then I check your unpacked folder.";
    public const string FolderCheckAsk = "To do these steps another time, type the English word: later";
    // After Enter: all files are there.
    public static string FolderArrived(object count, string folder) => count is 1 ? $"The file is in {Whole(folder)}." : $"All {count} files are in {Whole(folder)}.";
    // After Enter, once the belts were taken out: nothing of them is left in the folder.
    public static string FolderClean(string folder) => $"The belt slots are out of {Whole(folder)} now.";
    // After Enter: some files aren't there, or are others than those to copy. FolderCheckAsk comes again, after the steps when they are new ones.
    public static string FolderMissing(object missing, object count, string folder, string file) => $"{(count is 1 ? "The file" : $"{missing} of the {count} files")} {(missing is 1 ? "isn't" : "aren't")} in {Whole(folder)} yet, or the old {(missing is 1 ? "file is" : "files are")} still there. {(missing is 1 ? "This is the file:" : "One of them is")} {Whole(file)}. Do the steps again. If Windows asks, choose Replace. If that doesn't help, check if you pasted {(count is 1 ? "the file" : "the files")} into the wrong folder.";
    // After Enter: some of the files these were to replace have changed since, so a mod has gone in. The files were made again. The new steps follow, then FolderCheckAsk.
    public static string FolderChanged(object count) => $"Your unpacked folder has changed since I made these files. A new mod is probably the reason. The files don't fit any more, so I've made new files ({count}). Do the steps again:";
    // After Enter: all were copied, but the folder still needs others, for example because a new mod wins over them. The files were made again. The new steps follow, then FolderCheckAsk.
    public static string FolderAgain(object count) => $"Your unpacked folder needs more files ({count}). A new mod is probably the reason. Do the steps again:";
    // After Enter: some files of the list are still there. FolderCheckAsk comes again, after the steps when they are new ones.
    public static string FolderLeft(object left, string file) => left is 1 ? $"1 of the files on the list is still there: {Whole(file)}." : $"{left} of the files on the list are still there, such as {Whole(file)}.";
    // After Enter: something has one of the files open. FolderCheckAsk comes again.
    public const string FolderBusy = "Something is still using the files. Wait a moment, then press Enter again.";
    // After "later" at FolderCheckAsk.
    public const string FolderLater = "OK. Do the steps before you install or change another mod, and before you repack.\nDo you want to know where the steps are? Start this program again. It shows you.";
    // Only for the command line "files", when there are no belts to write files for.
    public const string FolderNotYet = "The belt slots aren't in your game, or a part of them is missing. Add or repair them first. Nothing was written.";
    // After this part, but not in option 4: when there is a backup or files for the unpacked folder. They are listed below it.
    public const string StaysTitle = "This takes up space on your disk now:";
    // Below StaysTitle, behind its size.
    public static string StaysBackup(string folder) => $"Your backup in {Whole(folder)}. Delete it when you don't need it.";
    // Below StaysTitle, behind its size.
    public const string StaysFiles = "The files for your unpacked folder. Once you've copied them, start this program again. It then deletes these copies.";
    // Below StaysTitle, behind its size: what this program keeps in grb-belts.
    public static string StaysBefore(string file) => $"Parts of your old {file}, in the folder grb-belts in your game folder. Keep them. If nothing else changes that file, choice 2 in the menu uses them to give you back exactly the file you had. Then it deletes them.";
    // The same as StaysFiles, when DELETE THESE FILES.txt is in it.
    public const string StaysFilesList = "The files for your unpacked folder, and a list of files to delete there. Once you've done both, start this program again. It then deletes these copies and the list.";
    // The same, when there is only that list.
    public const string StaysList = "A list of files to delete in your unpacked folder. Once you've deleted them, start this program again. It then deletes the list.";

    // ================= Option 2: take the belts out =================

    // First thing after choosing 2.
    public const string RemoveWhat = "This takes out the whole Belts category: the belt slots, their names, the belt mods in them, Belt Basic and Belt Raid. If you add the belt slots again later, you have to install the belt mods again too.";
    // Below that.
    public const string RemoveFirst = $"First put on {GameStandard} in the game. To do that, open CUSTOMIZE, then GEAR SKINS, then {GameCategory}. Do the same in every outfit you've saved in CUSTOMIZE that has {GameBasic}, {GameRaid} or a belt from a slot. You can't wear these belts once they're out of the game.";
    // Below that.
    public const string RemoveNoStart = "If the game won't start any more, skip that step.";
    // The question after that.
    public const string RemoveAsk = "Type yes to take the belt slots out now (with the game closed), or press Enter to stop:";
    // Instead of all these, when the belts are out already and only the form of the files is wrong (after FoundListMoved).
    public const string RightAsk = "Type yes to put your game files right now (with the game closed), or press Enter to stop:";
    // Instead of RemoveDone and what follows it, after that.
    public const string RightDone = "DONE. Your game files are right again, and you can play.";
    // When there was nothing to take out.
    public const string RemoveNothing = "There are no belt slots in your files. Nothing was changed.";
    // When the belts are out. RemoveSame or RemoveOthers follows in the same line.
    public const string RemoveDone = "DONE. The belt slots are out.";
    // Behind RemoveDone, when nothing else has changed the files since.
    public const string RemoveSame = "Your game files are exactly as they were before you added the belt slots.";
    // Behind RemoveDone in every other case, such as when a mod was installed since.
    public const string RemoveOthers = "Nothing else in your game was changed.";
    // The last line of option 2, when nothing the player still needs is left in the program's folder.
    public static string RemoveReport(string details) => $"You can delete the folder grb-belts in your game folder now. You only lose {details}, the report of the last runs.";

    // ================= Option 5: another name for a slot (also asked in option 3) =================

    // First thing after choosing 5.
    public const string RenameWhat = "You can give a slot a name of its own. The Belts menu in the game shows it, and the tooltip still says which slot it is.";
    // The question after that.
    public static string RenameWhich(string slots) => $"Which slot, {slots}? Type its number, or press Enter to stop:";
    // The question after that. Also in option 3, after the slot and NeedAddOne. "no" stays as it is: the player types it.
    public static string NumberAsk(string number) => $"Put the slot's number in front of its name, like '{number} Wolf Belt'? The game sorts belts by name, so this keeps your slots in order in the menu. Press Enter for yes, or type no.";
    // After another answer than those two. NumberAsk comes again.
    public const string NumberAgain = "Please press Enter for yes, or type no.";
    // The question for the name, after no at NumberAsk.
    public static string RenameAsk(string slot, string now, object most) => $"{slot} is called '{now}'. Type its new name (up to {most} characters), or press Enter to stop. A new name changes your game files, and if you use {Tool}, you have to copy extra files into your unpacked folder:";
    // The same, when the slot has a name of the player's already.
    public static string RenameAskBack(string slot, string now, object most) => $"{slot} is called '{now}'. Type its new name (up to {most} characters). To call it '{slot}' again, type: usual. Either way, I change your game files, and if you use {Tool}, you have to copy extra files into your unpacked folder afterwards. To stop, press Enter:";
    // The question for the name, after yes at NumberAsk, when the slot has no name of the player's yet.
    public static string RenameAskNumber(string slot, object most) => $"Type a name for {slot} (up to {most} characters, without the number), or press Enter to stop. I put the number in front of the name. That changes your game files, and if you use {Tool}, you have to copy extra files into your unpacked folder:";
    // The same, when it has one, but no number in front.
    public static string RenameAskAdd(string slot, string now, string numbered, object most) => $"{slot} is called '{now}'. Press Enter for '{numbered}', or type another name (up to {most} characters, without the number). I put the number in front of it. To call it '{slot}' again, type: usual. In all three cases, I change your game files, and if you use {Tool}, you have to copy extra files into your unpacked folder afterwards. To leave it as it is, type: keep";
    // The same, when it has one with the number in front, or one that is too long for the number.
    public static string RenameAskBackNumber(string slot, string now, object most) => $"{slot} is called '{now}'. Type its new name (up to {most} characters, without the number), and I put the number in front of it. To call it '{slot}' again, type: usual. Either way, I change your game files, and if you use {Tool}, you have to copy extra files into your unpacked folder afterwards. To stop, press Enter:";
    // The answer can't be a name. The question comes again.
    public static string RenameWrong(object most) => $"That name doesn't work. It can have up to {most} characters: A to Z, a to z, 0 to 9, spaces and the signs - . , : / ( ) + & ' ! % _";
    // The answer is "no", "y" or the like, which hardly anybody wants as a name. The question comes again.
    public const string RenameWord = "Please type a whole name, or press Enter.";
    // The answer is the usual name of another belt, or the category's name. The question comes again.
    public const string RenameTaken = "That name is taken. Please type another one.";
    // The game's files are changed.
    public static string RenameDone(string slot, string name) => $"DONE. {slot} is called '{name}' in your game now.";
    // The same, when it has its usual name again.
    public static string RenameBack(string slot) => $"DONE. {slot} has its usual name again.";

    // ================= Option 3: a belt mod for a slot =================

    // First thing after choosing 3.
    public const string ConvertWhat = $"This makes a belt mod ready for a slot. Your download isn't changed. You need {Tool} 1.3.7 or newer to put the new files into the game afterwards.";
    // Below that.
    public const string ConvertUnpack = $"Unpack the download (the .zip) first, into a folder of its own. Then give that folder, not {Tool}'s unpacked folder.";
    // The question after that.
    public const string ConvertPath = "Paste the path of the download's top folder, the one with everything in it, or press Enter to stop:";
    // After the path.
    public const string ConvertLooking = "Looking for the belt slots in your game...";
    // After ConvertLooking.
    public const string ConvertReading = "Reading the download...";
    // When the download has several versions of the belt. They are listed below it, with numbers.
    public static string VersionList(object count) => $"There are {count} versions of the belt in it. The names come from the mod's files:";
    // Above the versions that are in one folder of the download. Not when each version has a folder of its own: then the folder stands beside its number.
    public static string VersionFolder(string folder) => $"In the folder {Whole(folder)}:";
    // Beside a version's number, where versions differ in it. In VersionCommon, where they don't.
    public const string VersionThigh = "pistol at the thigh";
    // Beside a version's number, where versions differ in it.
    public const string VersionHolster = "own holster";
    // In VersionCommon, when all versions have a holster of their own: beside a part called "holster" that only some have, "own holster" read like a contradiction.
    public const string VersionAllHolster = "the pistol on the belt";
    // Beside a version that has none of the parts the others differ in.
    public const string VersionPlain = "nothing else";
    // Beside a version whose parts have the same names as those of one above it.
    public static string VersionSame(object number, string details) => $"the same parts as {number}, from other files (see {details})";
    // Beside a version that differs from one above it only in what isn't seen on the belt: a skeleton part, another holster.
    public static string VersionWith(object number, string parts) => $"like {number}, but with {parts}";
    // The same, when it only lacks something.
    public static string VersionWithout(object number, string parts) => $"like {number}, but without {parts}";
    // The same, when it has something else instead.
    public static string VersionWithAndWithout(object number, string parts, string missing) => $"like {number}, but with {parts} and without {missing}";
    // Beside a version whose own folder lacks files that other folders of the download have, each with another content: the one they are taken from.
    public static string VersionBorrowed(string folder) => $"with the files from the folder {Whole(folder)}";
    // Above the list, as a note: a version had to be left out for such files.
    public static string VersionUnassigned(string files) => $"I had to leave a version out. The download has several different files for this: {files}. None is in that version's own folder, so I can't tell which one it needs.";
    // Above the list, as a note: belts that this program made ready for a slot lie in the folder too.
    public static string VersionMade(string folders) => $"These folders have belts that I made for a slot, so I leave them out: {folders}.";
    // Above the versions that are in no folder of the download, when others are.
    public const string VersionNoFolder = "Not in a folder:";
    // Behind the word for a holster or a skeleton part in VersionWith, VersionWithout and VersionWithAndWithout, where that word doesn't say it.
    public const string WordHolster = "holster";
    public const string WordSkeleton = "skeleton";
    // Beside its number, when each version has a folder of its own but this one.
    public const string VersionTop = "not in a folder";
    // Behind the download's name, once a version of several is chosen: in ConvertDone and InstallTitle.
    public static string VersionOf(string belt, object number) => $"{belt}, version {number}";
    // Below the list, once.
    public static string VersionCommon(string parts) => $"All versions have: {parts}.";
    // In details.txt: the table a version comes from, when the belt is one row of it.
    public static string VersionRow(object row, string table) => $"row {row} of {table}";
    // The same for several rows, in LeftMissing.
    public static string VersionRows(string rows, string table) => $"rows {rows} of {table}";
    // Below that list, as a note, when something in the download couldn't be used.
    public static string VersionMissing(string details) => $"Is the version you want missing? The reason is in {details}.";
    // Above that list, when the author's own program shows the belt's parts by a menu in the game.
    public const string VersionMenu = "This belt comes with an extra menu in the game, where you pick its holster and its other parts. If you don't use that menu, don't take a version that needs it, or you'd see all its pieces at once. If you use the menu, take one that needs it. In a version with every accessory, you switch the accessories in the menu, but not the holster. In the version with all parts, you switch the holster there too.";
    // Beside a version's number: with that holster, and everything else as the author has set it.
    public static string VersionPick(string holster) => $"the holster '{holster}', works without the extra menu";
    // The same: with that holster, and everything else that the menu can switch.
    public static string VersionEvery(string holster) => $"the holster '{holster}' with every accessory, needs the extra menu";
    // Beside the last number.
    public const string VersionWhole = "all parts, also every holster, needs the extra menu";
    // Behind the belt's name, once a version with a holster is chosen: in ConvertDone, InstallTitle and the new folder's name.
    public static string VersionPicked(string belt, string holster) => $"{belt}, {holster}";
    // The same for one with every accessory.
    public static string VersionPickedEvery(string belt, string holster) => $"{belt}, {holster}, every accessory";
    // The question after that list.
    public const string VersionAsk = "Which one do you want? Type its number, or press Enter to stop:";
    // The parts of the belt are listed below it, with numbers.
    public const string PartList = "The belt is made of (the names come from the mod's files):";
    // Beside a part in that list.
    public const string PartGame = "a part from the game itself";
    // The last one in that list, when the belt has a holster of its own.
    public const string PartPistol = "the pistol in the belt's own holster";
    // Beside PartPistol.
    public const string PartHolster = "without it, the pistol stays in its usual place";
    // The question after that list.
    public const string PartAsk = "Press Enter to keep everything. Or type the numbers of the parts you don't want, like 2, 3:";
    // The answer to PartAsk wasn't a number of the list. ConvertNothing follows, and it ends.
    public static string PartWrong(string typed) => $"'{typed}' isn't one of the numbers.";
    // After PartAsk, when the belt itself is among the parts to leave out, and others are left.
    public const string PartBelt = "You're leaving out the belt itself. This could cause problems in the game.";
    // The question after that.
    public const string PartBeltAsk = "Type yes to leave it out anyway, or press Enter to stop:";
    // After PartAsk, when the holster is kept.
    public const string HolsterOwn = "The pistol goes into the belt's own holster.";
    // Behind HolsterOwn, when the holster can't be left out and so isn't in the list above.
    public const string HolsterHolds = "You can't change that with this belt, because its pouches hang on the same part.";
    // Below HolsterOwn, as a warning, when that isn't certain.
    public const string HolsterMay = "With some gear the pistol may still sit at your thigh.";
    // After PartAsk, when the belt has no holster or the player has left it out.
    public const string HolsterThigh = "The pistol stays at your thigh, or in a holster you wear as a separate item.";
    // Once the colour is settled, when the belt gets EDIT COLOR and has no holster of its own.
    public const string HolsterCamo = "A holster you wear as a separate item keeps your vest's camo.";
    // The same as HolsterThigh, when a mod has taken the game's own holster out of the game.
    public const string HolsterNone = "One of your mods has taken the game's own holster away, so the pistol goes where your other gear puts it. If you can't see it, wear a holster as a separate item.";
    // In the texts about the colour below: what they are about, when nothing was left out and it is so for all of the belt. Else its parts by their names, "the fanny pack and the radio",
    // in words that fit one part as well as several.
    public const string ColourOfBelt = "this belt";
    // The same: one part.
    public static string ColourOfPart(string part) => $"the {part}";
    // The same, when it would be more than three names.
    public const string ColourOfRest = "all the parts you keep", ColourOfMost = "most of the parts", ColourOfSome = "some of the parts";
    // After the line about the pistol, when the belt has a colour of its own. Also below ConvertDone and in HOW TO INSTALL.txt, for such a belt or after yes at ColourAsk.
    public static string ColourOwn(string what) => $"You pick the colour of {what} in the game with EDIT COLOR.";
    // After the line about the pistol, when no part has a colour that changes.
    public static string ColourFixed(string what) => $"The colours of {what} are fixed, so EDIT COLOR doesn't change them.";
    // After the line about the pistol, when parts follow the vest. ColourAsk comes next.
    public static string ColourVest(string what) => $"Your vest decides the colour of {what}. Do you want to pick the colour yourself with EDIT COLOR? Some small parts may not change.";
    // The question after ColourVest.
    public const string ColourAsk = "Type yes to use EDIT COLOR, or press Enter to keep your vest's colour:";
    // Below ConvertDone and in HOW TO INSTALL.txt: Enter at ColourAsk, or anything but yes.
    public static string ColourKeptVest(string what) => $"Your vest decides the colour of {what}. EDIT COLOR doesn't change it.";
    // Below ConvertDone and in HOW TO INSTALL.txt: a belt with fixed colours.
    public const string ColourKeptFixed = "The colours are as the mod's author made them. EDIT COLOR doesn't change them.";
    // Before SlotAsk, when slots have a belt already, or an earlier run of option 3 has made one for them.
    public static string SlotTaken(string slots) => $"These slots have a belt, or you've made one ready for them: {slots}. If you pick one of them, the new belt replaces the old one.";
    // The question for the slot. SlotEnterFree, SlotEnterNew or SlotEnterStop follows in the same line.
    public static string SlotAsk(object last) => $"Which slot, 1 to {last}?";
    // Behind SlotAsk, when a slot in the game is free.
    public static string SlotEnterFree(string slot) => $"(Enter for {slot}, the next free one)";
    // Behind SlotAsk, when the game has no free slot, or no belts yet, and the slot has to be added.
    public static string SlotEnterNew(string slot) => $"(Enter for {slot}, which I add to your game)";
    // Behind SlotAsk, when all 99 slots are taken.
    public const string SlotEnterStop = "(Enter to stop)";
    // The slot that was picked is one of those in SlotTaken.
    public static string SlotReplace(string slot) => $"Slot {slot} is already taken. Type yes to replace its belt, or press Enter to stop:";
    // After the slot's name.
    public const string ConvertComparing = "Comparing the belt with your other mods...";
    // The question for the new folder. OutputEnter or OutputPaste follows in the same line.
    public const string OutputAsk = "Where should the new files go?";
    // Behind OutputAsk.
    public static string OutputEnter(string folder) => $"(Enter for {Whole(folder)})";
    // Behind OutputAsk, when the program has no folder to offer.
    public const string OutputPaste = "Paste the path of a new folder, or press Enter to stop:";
    // After ConvertLooking, when the unpacked folder has the belts and the game doesn't. ConvertNothing follows, and it ends.
    public const string NeedRepack = $"The belt slots aren't in your game, but they are in your unpacked folder.\n{RepackNotUpdated}\nIf not, {RepackTwo}. After that, start this program again. If the belt slots still aren't in your game, choose 1 in the menu.";
    // The slot isn't in the game yet, because no belts are. NeedAddAll comes next.
    public const string NeedBelts = "Your game doesn't have any belt slots.";
    // The slot isn't in the game yet, the others are. NeedAddOne comes next.
    public static string NeedSlot(string slot) => $"Your game doesn't have slot {slot} yet.";
    // The slot can't be used yet. NeedUpdate comes next.
    public const string NeedOlder = "The belt slots in your game are from an older version of this program.";
    // The slot can't be used yet. NeedRepair comes next.
    public const string NeedPart = "The belt slots in your game have to be repaired first.";
    // The question after NeedBelts.
    public const string NeedAddAll = "Type yes to add them now, or press Enter to stop:";
    // The question after NeedSlot.
    public const string NeedAddOne = "Type yes to add it now, or press Enter to stop:";
    // The question after NeedOlder.
    public const string NeedUpdate = "Type yes to bring them up to date now, or press Enter to stop:";
    // The question after NeedPart.
    public const string NeedRepair = "Type yes to repair them now, or press Enter to stop:";
    // After NumberAsk, answered with no: the question for its name in the game.
    // "sure", here and in the three below: the game's files change with every answer, because the slot is added too, or the belt slots are updated or repaired.
    public static string NameAsk(string belt, string now, object most, bool sure) => $"What should the slot be called in the game? Press Enter for '{belt}', or type another name (up to {most} characters). {NameAskKeep(now, sure)}";
    // The same, when the belt's own name can't be a slot's, or the slot is called so already.
    public static string NameAskOwn(string now, object most, bool sure) => $"What should the slot be called in the game? Press Enter to keep '{now}', or type another name (up to {most} characters). {NameAskOther(sure)}";
    // The same as NameAsk, after yes at NumberAsk. The name it offers has the number.
    public static string NameAskNumber(string belt, string now, object most, bool sure) => $"What should the slot be called in the game? Press Enter for '{belt}', or type another name (up to {most} characters, without the number). I put the number in front of it. {NameAskKeep(now, sure)}";
    // The same as NameAskOwn, after yes at NumberAsk.
    public static string NameAskOwnNumber(string now, object most, bool sure) => $"What should the slot be called in the game? Press Enter to keep '{now}', or type another name (up to {most} characters, without the number). I put the number in front of it. {NameAskOther(sure)}";
    // The end of NameAsk and NameAskNumber.
    static string NameAskKeep(string now, bool sure) => $"{(sure ? "Whatever you answer" : "Either way")}, I change your game files, and you have to copy extra files into your unpacked folder afterwards. To leave it as '{now}', type: keep";
    // The end of NameAskOwn and NameAskOwnNumber.
    static string NameAskOther(bool sure) => sure ? "Either way, I change your game files, and you have to copy extra files into your unpacked folder afterwards:"
        : "Another name changes your game files, and you have to copy extra files into your unpacked folder afterwards:";
    // The slot is in the game now. The belt's files are written then, the part about the unpacked folder follows, and ConvertDone comes last.
    public static string NeedDone(string slot) => $"{slot} is in your game now.";
    // Instead of NeedDone, when the slot has just been added and got a name too.
    public static string NeedDoneNamed(string slot, string name) => $"{slot} is in your game now, and it's called '{name}'.";
    // The same, when it had another name and gets its usual one back.
    public static string NeedDoneBack(string slot) => $"{slot} is in your game now, and it has its usual name again.";
    // Below that, when the belt's files are written and the part about the unpacked folder comes first.
    public const string ConvertMade = "The belt's files are ready too. Before you install them, there's one more step:";
    // The same as NeedDone, when the slot was there and only got another name.
    public static string NameDone(string slot, string name) => $"{slot} is called '{name}' in your game now.";
    // The same, when it has its usual name again.
    public static string NameBack(string slot) => $"{slot} has its usual name again.";
    // The new files are written. One of the texts about the colour follows below it.
    public static string ConvertDone(string belt, string slot, object count, string folder) => $"DONE. '{belt}' is ready for {slot}: {count} files in {Whole(folder)}";
    // The last line of option 3.
    public const string ConvertNext = "The belt mod isn't in the game yet. Open HOW TO INSTALL.txt in that folder and follow the steps.";
    // A line of its own when the player stops option 3. Also behind some of the Stop texts, when it is so.
    public const string ConvertNothing = "Nothing was written.";

    // ================= HOW TO INSTALL.txt =================

    // The heading.
    public static string InstallTitle(string belt, string slot) => $"HOW TO INSTALL '{belt}' IN {slot}";
    // The first step, when the program knows no unpacked folder.
    public const string InstallNever = $"If you've never unpacked the game's files with {Tool}, or don't have that folder any more, unpack DataPC_patch_01.forge and DataPC_Resources_patch_01.forge now.\r\n\r\n   If you still have it, don't unpack the two again for this. You could lose the original files that your mods have replaced. Start GRB Belts instead, choose 4 in the menu and copy the files it gives you. Then go on with step 2.";
    // The first step, when it knows the unpacked folder.
    public static string InstallSlotThere(string slot) => $"If {slot} isn't in your unpacked folder yet, or you're not sure, start GRB Belts and choose 4 in the menu. It gives you the files that are missing.";
    // A step in between, when the program knows no unpacked folder, or finds no TEAMMATE_Template.data in it. InstallUnpackFirst follows in the same line.
    public const string InstallUnpack = "Unpack TEAMMATE_Template.data too, if you haven't yet. It's in the folder DataPC_patch_01.forge in your unpacked folder.";
    // A step in between, when that file isn't unpacked yet. InstallUnpackFirst follows in the same line.
    public static string InstallUnpackFile(string file, string folder) => $"Unpack {file} too, if you haven't yet. It's in the folder DataPC_patch_01.forge in your unpacked folder. You get the folder {folder}.";
    // A step in between, when that file is only unpacked in part. InstallUnpackFirst follows in the same line.
    public static string InstallUnpackAgain(string folder, string file) => $"Your folder {folder} isn't complete. Move it somewhere else. Then unpack {file} with {Tool}, and copy the files from the folder you moved into the new one.";
    // Behind each of the three steps in between.
    public const string InstallUnpackFirst = "Do this before you copy the belt, or the next repack breaks your game.";
    // The step for the files, when it knows the unpacked folder.
    public static string InstallCopy(string folder) => $"Don't rename any files. {InstallFolders} into {folder}. If Windows asks, choose Replace.";
    // The step for the files, when it knows no unpacked folder.
    public const string InstallCopyYours = $"Don't rename anything else. {InstallFolders} into your unpacked folder. If Windows asks, choose Replace.";
    // In both.
    const string InstallFolders = "Next to this text file, there are folders with names that begin with DataPC. Copy these folders";
    // The step before the one for the files, when the player's own number of that folder isn't known.
    public static string InstallRename(string folder) => $"Step 2 gives you a folder called {folder}. The number in front can be another one on your PC. If it is, find this folder next to this text file and give it the same name as yours:{"\r\n"}   DataPC_patch_01.forge\\Extracted\\{folder}";
    // The step for the repack.
    public const string InstallRepack = $"Repack these three with {Tool} 1.3.7 or newer, in this order:\r\n   first TEAMMATE_Template.data\r\n   then DataPC_patch_01.forge\r\n   then DataPC_Resources_patch_01.forge";
    // The last step.
    public static string InstallPick(string slot) => $"Open {GameWhere} Pick {slot}.";
    // Below the steps and the line about the colour.
    public const string InstallStaying = "Leave the belt's files in your unpacked folder, or the next repack takes the belt out again.";
    // Below that. CopyNotFresh follows, when the program knows the unpacked folder: else InstallNever has said it.
    public const string InstallTwice = "Do you also have this belt on another item, like an eye colour? You can keep that, but don't wear both, or you see the belt twice.";
    // Instead of InstallTwice, for a version with every accessory: once the steps that EverySteps names are done, the other belt has no pistol, or has it in the wrong place.
    public const string InstallTwiceEvery = "Do you also have this belt on another item, like an eye colour? You can keep that, but don't wear it any more. Its pistol can be gone or in the wrong place.";
    // Instead of InstallTwice, for a version with a holster that works without the menu: PickSteps takes the belt out of the menu.
    public const string InstallTwicePick = "Do you also have this belt on another item, like an eye colour? You can keep that, but don't wear it any more. Without the extra menu, it can show all its holsters at once.";

    // ================= HOW TO COPY.txt =================

    // The heading, when the belts go into the unpacked folder.
    public const string CopyTitle = "HOW TO COPY THE BELT SLOTS INTO YOUR UNPACKED FOLDER";
    // The heading, after the belts were taken out (option 2).
    public const string CopyTitleOut = "HOW TO TAKE THE BELT SLOTS OUT OF YOUR UNPACKED FOLDER";
    // Below the heading.
    public const string CopyWhen = "Do these steps before you install or change another mod, and before you repack.";
    // Below that, only in the file.
    public const string CopyChanged = $"{CopyNew}\nAre there no new files? Then choose 4 in the menu. If there's no 4 in the menu, do what the window tells you.";
    // The same, after the belts were taken out. (After a repack that put them back into the game, a start doesn't make such files again.)
    public const string CopyChangedOut = $"{CopyNew}\nDoes the window say THE BELT SLOTS ARE IN PLACE, or are there no new files? Then choose 2 in the menu. If there's no 2 in the menu, the belt slots are already out of your unpacked folder. Then you don't have to do these steps.";
    const string CopyNew = "Did you install or change a mod after GRB Belts made these files?\nThen don't use these files. Start GRB Belts again. It makes new files when it starts.";
    // Below that, only in the file.
    public const string CopyBackup = "Do you want a backup?\nThen first copy these two folders from your unpacked folder to another folder: DataPC_patch_01.forge and DataPC_Resources_patch_01.forge.";
    // In front of the steps, when there are files to copy. Also in the window, below FolderLate.
    public const string CopyNames = "Don't rename the folders or the files.";
    // The steps, one a line, with a number in front. Also in the window. The first one, with the path of the folder this program has made below it.
    public const string CopyOpen = "Open this folder in Windows File Explorer:";
    // When both folders have files.
    public static string CopyFolders(string folders) => $"Copy these two folders: {folders}.";
    // When only one folder has files.
    public static string CopyFolder(string folder) => $"Copy this folder: {folder}.";
    // With the path of the unpacked folder below it.
    public const string CopyOpenInto = "Open your unpacked folder:";
    // After CopyFolders.
    public const string CopyPasteAll = "Paste the two folders there. If Windows asks, choose Replace.";
    // After CopyFolder.
    public const string CopyPaste = "Paste the folder there. If Windows asks, choose Replace.";
    // When there are files to delete, with the path of DELETE THESE FILES.txt below it.
    public const string CopyOpenList = "Open this list of files:";
    // After that, when the unpacked folder's path stands in a step above.
    public const string CopyDelete = "Delete the files on this list from your unpacked folder.";
    // The same when it doesn't, with that path below it.
    public const string CopyDeleteThere = "Delete the files on this list. They're in your unpacked folder:";
    // Below the steps, only in the window: it says where the player finds CopyDeleteLine.
    public static string CopyDeleteHow(string file) => $"Are there many files on the list? Then open {file}. It's in the same folder as the list.\nIt has a command that deletes the files for you.";
    // In front of the steps, only in the file, when the list has a copy of this file of the game: this program's, or a mod's that is the same. With the number of the step that opens the list.
    public static string CopyDeleteOwn(string file, object step) => $"One of the files on the list in step {step} has a name from the game: {file}.\nYou can delete it like the other files. It's only a copy that GRB Belts or another mod made.\nThe game's own file stays in DataPC.forge.";
    // Below the steps, only in the file, when there is a list: steps of their own, with the number of the step they stand for.
    public static string CopyDeleteWindows(object step) => $"Are there many files on the list? Then Windows can delete them for you.\nWindows deletes the files forever. They don't go into the recycle bin.\nDo these steps instead of step {step}:";
    public const string CopyDeleteOpen = "Open the folder with DELETE THESE FILES.txt in Windows File Explorer.";
    public const string CopyDeleteShell = "Click the address bar at the top. Type powershell and press Enter. A new window opens.";
    // The line CopyDeleteLine follows below it.
    public const string CopyDeletePaste = "Paste this command into the new window and press Enter:";
    public const string CopyDeleteEnd = "Wait until you see the folder's path again. Then close the new window.";
    // The line itself. It mustn't have a sign that chat programs eat or change, such as _ * ~ or `, because players send each other such lines.
    public const string CopyDeleteLine = "Get-Content -Encoding UTF8 'DELETE THESE FILES.txt' | ForEach-Object { Remove-Item -LiteralPath $PSItem }";
    // The last line of the file.
    public const string CopySearch = $"Do you want to search for a file? Use Windows File Explorer. The search in {Tool} doesn't look into subfolders.";
    // Below the steps, only in the file, after FolderPlay and FolderStay or one of the pairs below them.
    public const string CopyRepack = "When you install your next mod, repack as usual.";
    // Instead of all these, when a repack brings belt mods back into their slots.
    public static string CopyRepackLost(string slots) => $"{RepackNotUpdated}\nIf not, wait until GRB Belts has checked your unpacked folder. Then {RepackTwo}. This brings back the belt mods of these slots: {slots}. If they don't come back, install them again.";
    // Below the steps, only in the file. It quotes the beginning of FolderCheck.
    public const string CopyCheck = "When you're done, let GRB Belts check your unpacked folder:\n  - Does GRB Belts still show \"When you're done, press Enter\"? Then press Enter.\n  - Have you closed GRB Belts, or typed the word \"later\"? Then start GRB Belts again. It checks your unpacked folder before it shows the menu.";
    // Below that, only in the file. Not after the belts were taken out.
    public const string CopyStaying = "Don't delete the belt slots' files from your unpacked folder later.\nIf you do, the next repack takes the belt slots out of your game.";
    // Below that, only in the file (CopySearch is the last line there). Also the last lines of HOW TO INSTALL.txt, when it knows the unpacked folder.
    public const string CopyNotFresh = "Do you want to unpack the two .forge files again? First read README.txt, under UNPACKING THE TWO .FORGE FILES AGAIN.\nDo the steps there. If you unpack the two .forge files without these steps, you lose the original files that your mods replaced.";

    // ================= Notes: lines that begin with "Note:" =================

    // The form of every note. Each text below goes in as the note. Those for "adding" come in option 1, in options 3 and 5 when they change the game's files, and after "back"; the command "check" shows them too, and other starts only write them into details.txt.
    public static string NoteLine(string note) => $"Note: {note}";
    // Adding: a mod has changed one of the two belts of the game.
    public static string NoteBeltChanged(string belt) => $"One of your mods has changed the game's own belt, so {belt} looks the way that mod made it.";
    // Adding: a mod has renamed the category that the belts stand in.
    public const string NoteRenamed = "One of your mods has given the Belts category another name. Look for the belts under that name.";
    // Adding: the records that keep the "!" away couldn't be made for the belts.
    public const string NoteMarkedBelts = "In the menu, the belts will show a \"!\" again every time you start the game. It does no harm.";
    // Adding: the same for some of the colours in EDIT COLOR.
    public const string NoteMarkedColours = "In the menu, some of the belts' colours will show a \"!\" again every time you start the game. It does no harm.";
    // Adding: the texts of one language couldn't be changed.
    public static string NoteNoNames(string language) => $"The belts have no names if you play in {language}.";
    // Adding: gear of a mod is made in a way the belts can't be added to.
    public const string NoteVests = $"With some vests from your mods, the belts may not show. (Their names are in {FileDetails}.)";
    // Adding: a mod has changed where every character's pistol sits.
    public const string NoteHolster = "One of your mods has changed the pistol holster. With some gear the pistol may sit at your thigh, even if the belt has its own holster.";
    // Option 3: the belt names something that is neither in the download nor in the game.
    public const string NotePartMissing = "A part of this belt is missing, maybe its holster. If you didn't give the whole download, close this window and start again with all of it. If you did, ask the mod's author.";
    // Option 3, a version with one holster of a belt that has its own menu in the game: which of the belt's parts it has.
    public static string NotePicked(string left) => $"This version has the holster you picked, and the other parts that the belt's extra menu shows at first. These parts are left out: {left}. I mostly go by their names, so check this list and the one below. If you want one of them, close this window, start again, take the version with this holster and every accessory, and leave out all the parts you don't want. It then works without the extra menu too.";
    // Instead of NotePicked for a version with every accessory. What is left out mostly belongs to another holster.
    public static string NoteEvery(string left) => $"This version is for the belt's extra menu in the game. Without that menu, you see every piece you keep below at once, so leave out all the ones you don't want to see. It has the holster you picked and every accessory. These parts are left out, because the menu doesn't show them with this holster: {left}. I mostly go by their names, so check this list and the one below. If a part you want is missing, close this window, start again and take the version with all parts.";
    // Instead of NoteEvery, when nothing is left out.
    public const string NoteEveryAll = "This version is for the belt's extra menu in the game. Without that menu, you see every piece you keep below at once, so leave out all the ones you don't want to see.";
    // A version with every accessory, once it is made: below the colour's line after ConvertDone, and in HOW TO INSTALL below InstallStaying. EverySteps follows as a line of its own.
    public static string EveryHolster(string holster) => $"If you use the belt's extra menu, pick '{holster}' there too when you wear this belt. The menu hides this belt's other holsters, in every slot.";
    // Below EveryHolster. It names a heading of README.txt.
    public const string EverySteps = "Is that menu in your game? Then do the steps in README.txt before you play, under BELTS WITH AN EXTRA MENU. If you don't, the menu can put the pistol in the wrong place.";
    // In the same two places, for a version with a holster that works without that menu.
    public const string PickSteps = "Is the belt's extra menu in your game? Then do the steps in README.txt before you play, under BELTS WITH AN EXTRA MENU. If you don't, the menu can hide this belt's holster and other parts.";
    // Option 3, a version with one holster: parts whose place in the belt's menu the mod's files don't say.
    public static string NoteUnsure(string parts) => $"I can't tell when the belt's extra menu shows these parts, so they're all in: {parts}. Leave out the ones you don't want below.";
    // Option 3, a version with one holster: the place for the pistol that the belt's menu has can't be used.
    public const string NoteNoPlace = "I couldn't fit the pistol to this holster, so it may sit a little off.";
    // Option 3, a version with one holster that works without the menu: the pistol goes to the holster's place, but another choice in that menu moves it too.
    public const string NoteOtherPlace = "In the belt's extra menu, another part can move the pistol too. This version doesn't do that. The pistol goes to the holster you picked.";
    // Option 3, a version with all parts, when the belt's menu in the game moves the pistol.
    public const string NoteWholePlace = "Only this belt's extra menu in the game moves the pistol to fit each holster. Without that menu, the pistol may sit a little off.";
    // Option 3, above the list of versions: the belt's menu has nothing about the pistol's place for any of its holsters.
    public const string NoteNoPlaces = "The settings of this belt's extra menu don't say where the pistol goes with each holster. So it may sit a little off in a version with one holster. If you've changed the menu's files, for example Holster.ini, stop here, put the author's files back and start again.";
    // Option 3, above the list of versions: the download has no usable settings for the belt's menu, but the game folder has, in this folder of it.
    public static string NoteMenuInGame(string folder) => $"The folder you gave doesn't have all the settings of this belt's extra menu, so I use the ones in your game folder, in {Whole(folder)}.";
    // Option 3, above the list of parts: several of the belt's parts are called holsters, and there is no version for each.
    public static string NoteAllHolsters(string holsters) => $"These parts have to do with a holster: {holsters}. Some belts have an extra menu in the game, where you pick the holster. If you use that menu, keep all parts. If not, leave out the holsters you don't want below, or you may see several at once.";
    // Behind NoteAllHolsters: there are menus in the game folder, but none is clearly this belt's, or there are two of them that aren't the same.
    public const string NoteMenuWhich = "Your game folder has settings for a belt menu, but I can't tell which of them belong to this belt. If you know which ones do, copy that belt's settings folder into the download folder you gave me, then start this program again and choose 3. You may then be able to pick a version for each holster.";
    // Option 3, above the list of parts: the download lacks files of the belt that the player's game has, most often because the belt is installed already.
    public static string NoteInstalled(int files, string details) => $"{(files == 1 ? "One of this belt's files isn't" : $"{files} of this belt's files aren't")} in the folder you gave. Your game has {(files == 1 ? "it" : "them")} from a mod you installed before, so I use {(files == 1 ? "that one" : "those")}. {(files == 1 ? "It" : "They")} could be from another version of the belt. If you didn't give the whole download, close this window and start again with its top folder. ({(files == 1 ? "Its name is" : "The names are")} in {details}.)";
    // Option 3: the belt is only for the male body.
    public const string NoteMaleOnly = "The author made this belt only for the male body. On the female body it may not fit well.";
    // Option 3: the belt is only for the female body.
    public const string NoteFemaleOnly = "The author made this belt only for the female body. On the male body it may not fit well.";
    // Option 3, after the line about the pistol: the download brings two different files for the same thing, in two of its folders. One of the next two follows in the same line.
    public static string NoteTwoFiles(string parts, string used, string other) => $"The download has two different files for these parts: {parts}. I use the ones in the folder {Whole(used)}, not those in the folder {Whole(other)}.";
    // Behind NoteTwoFiles, when the other ones belong to a version in the list.
    public const string NoteTwoFilesListed = "If you want the other ones, close this window, start again and pick the version they belong to.";
    // Behind NoteTwoFiles, when they belong to none.
    public const string NoteTwoFilesReplace = "If you want the other ones, close this window, put them in the place of these in the download's folder and start again.";
    // Your unpacked folder: one broken file.
    public static string NoteUnreadOne(string forge, string details) => $"One file in your {forge} folder can't be read. It stays as it is. (Its name is in {details}.)";
    // Your unpacked folder: several broken files.
    public static string NoteUnread(object count, string forge, string details) => $"{count} files in your {forge} folder can't be read. They stay as they are. (Their names are in {details}.)";
    // Your unpacked folder: two files with one number, and the belts need one of them.
    public static string NotePairNeeded(string details) => $"The belt slots need a file that's in your unpacked folder twice, so don't copy anything yet. If I ask you to press Enter when you're done, type the word later. Then close this program. Keep the file from the mod you want and move the other one out of the folder. Then start this program again and choose 4 in the menu. If you're not sure, first {AskHelpIn}. (Their names are in {details}.)";
    // The same for several files.
    public static string NotePairsNeeded(object count, string details) => $"The belt slots need {count} files that are in your unpacked folder twice, so don't copy anything yet. If I ask you to press Enter when you're done, type the word later. Then close this program. Of each two, keep the file from the mod you want and move the other one out of the folder. Then start this program again and choose 4 in the menu. If you're not sure, first {AskHelpIn}. (The list is in {details}.)";
    // Your unpacked folder: two files with one number that the belts don't need.
    public static string NotePairsOne(string details) => $"Two files in your unpacked folder have the same number. The belt slots don't need them, so you don't have to do anything. (Their names are in {details}.)";
    // Your unpacked folder: several such pairs.
    public static string NotePairs(object count, string details) => $"{count} pairs of files in your unpacked folder have the same number. The belt slots don't need them, so you don't have to do anything. (The list is in {details}.)";
    // Your unpacked folder: it holds other files than the game does, and there are files to copy.
    public const string NoteUnlike = $"Your unpacked folder isn't the same as your game right now. That's normal if you've copied mods in since your last repack. If not, don't repack, and {AskHelpIn}.";
    // Your unpacked folder: a file such as TEAMMATE_Template.data is there as a file and unpacked further, and only the file has these changes. TwiceAsk, TwiceFirst or TwiceMenu follows.
    public static string TwiceOnly(string files, object count, string names) => $"{files} is in your unpacked folder twice, as a file and as an unpacked folder. {(count is 1 ? "1 change of your mods is" : $"{count} changes of your mods are")} only in the file: {names}. If you repack the folder, you lose {(count is 1 ? "it" : "them")}.";
    // The question below it.
    public const string TwiceAsk = "Type yes to keep what's only in the file, also if you're not sure. If you took that mod out yourself, press Enter:";
    // Instead of that question in option 3, which makes no files for the unpacked folder.
    public const string TwiceFirst = "If you didn't take that mod out yourself, start this program again before you repack and choose 4 in the menu. There you can keep what's only in the file.";
    // The same above the menu, where choice 4 is right below.
    public const string TwiceMenu = "If you didn't take that mod out yourself, choose 4 before you repack. There you can keep what's only in the file.";
    // The same: both have these changes, but not the same ones.
    public static string TwiceOther(string files, string names) => $"{files} is in your unpacked folder twice, as a file and as an unpacked folder. These changes of your mods aren't the same in both: {names}. After a repack, your game has the ones from the folder. That's right if you've just copied a mod into it. If not, don't repack, and {AskHelpIn}.";
    // Your unpacked folder, and above the menu: other mods' changes that came back into the game (ModsBack), and files of these mods aren't in the folder.
    public static string NoteBackLeft(string names, bool one) => one
        ? $"I couldn't put this change of another mod into your unpacked folder: {names}. Files of that mod are missing there. The next repack would take the change out of your game again. Install that mod again before you repack."
        : $"I couldn't put these changes of your other mods into your unpacked folder: {names}. Files of these mods are missing there. The next repack would take the changes out of your game again. Install these mods again before you repack.";
    // Your unpacked folder: a file that is unpacked further, but not all of it is there.
    public static string NoteNotWhole(string file, string details) => $"You've unpacked {file}, but its folder isn't complete. A repack from it would break the game, so move that folder somewhere else. If a mod has put files into it, first copy the files I give you, if there are any. Then unpack {file} again (but not the two .forge files), and copy the mod's files from the folder you moved into the new one. ({details} says where it is.)";
    // Your unpacked folder: a folder from an older unpack that the belts can't go into.
    public static string NoteOldFolder(string file, string details) => $"There's an old unpacked folder of {file} that the belt slots can't go into. Don't repack from it. ({details} says which one it is.)";
    // Your unpacked folder: a folder from an older unpack that the belts can go into. NoteOldFolderBoth or NoteOldFolderLeave follows in the same line.
    public static string NoteOldFolderThere(string file, string details) => $"There's an old unpacked folder of {file}. ({details} says which one it is.)";
    // Behind NoteOldFolderThere, when there are files for the old folder too.
    public const string NoteOldFolderBoth = "There are files for it too, so copy them all.";
    // Behind NoteOldFolderThere, when there are none for it.
    public const string NoteOldFolderLeave = "You can leave it as it is.";
    // Your unpacked folder, and above the menu: a mod's files in a folder that has the name of TEAMMATE_Template.data but another number. Both folders are whole paths; "made" is the file a repack has already made of the wrong one, null for none.
    public static string NoteWrongFolder(string wrong, string right, string file, string? made) => $"{NoteWrongFolderIs(wrong)} Then move the mod's files into {Whole(right)}. {NoteWrongFolderEnd(file, made)}";
    // The same, when the right folder isn't there yet. "unpack" is TEAMMATE_Template.data, with its number when there are two files of that name; null when the right folder isn't complete: NoteNotWhole stands above it then.
    public static string NoteWrongFolderFirst(string wrong, string? unpack, string file, string? made) => $"{NoteWrongFolderIs(wrong)} Then {(unpack is null ? $"do what I say above about the folder of {file} that isn't complete" : $"unpack {unpack}")}, and move the mod's files into the new folder that you get. {NoteWrongFolderEnd(file, made)}";
    // The beginning of both. The files that this program gives for the folder were made for it as it is now, and a repack without them takes the belts out.
    static string NoteWrongFolderIs(string wrong) => $"A mod's files are in the wrong folder, so the mod doesn't work: {Whole(wrong)}. If I also tell you to copy files, or to choose 4 in the menu, do that first.";
    // The end of both.
    static string NoteWrongFolderEnd(string file, string? made) => $"Leave a readme or pictures where they are. If Windows asks if you want to replace a file, skip it, don't repack and {AskHelpIn}. Once the mod's files are out of the wrong folder, delete that folder, because repacking it can break your game. {(made is null ? "" : $"You've already repacked the wrong folder, so also delete the file {made}. It's in the folder DataPC_patch_01.forge in your unpacked folder. ")}Then repack {file}, then DataPC_patch_01.forge.";
    // The same places: such a file is still there, but no mod's files are left in the folder it was made of.
    public static string NoteWrongFile(string made) => $"In your unpacked folder, the folder DataPC_patch_01.forge has the file {made}. It was made by repacking a wrong folder. Delete this file before you repack again.";

    // ================= When it stops: the codes and their texts =================

    // The form of the texts below, when the program stops. In the part about the unpacked folder they stand in FolderFailed instead, and most of them in StopFolder too; the code is UNPACKED then.
    public static string StopLine(string problem) => $"STOPPED: {problem}";
    // Below it. Also after FolderFailed.
    public static string StopCode(string code) => $"(code {code})";
    // Behind many of the texts below, in the same line, when it is so. Also a line of its own when the player stops option 1, 2 or 5.
    public const string StopNothing = "Nothing was changed.";
    // Code CRASH: a mistake in the program itself. It has no STOPPED in front; StopCode follows below.
    public const string StopCrash = "SOMETHING WENT WRONG. Start this program again before you play. It checks the belt slots and tells you what to do.";
    // Code DISK: Windows couldn't read or write a file.
    public const string StopDisk = $"A file couldn't be read or written.\n{StopWait}\nClose the game's launcher. Then start this program again.\n{StopAgain}";
    // Code FOLDER: the folder was given on the command line.
    public static string StopNotGame(string folder) => $"'{Whole(folder)}' isn't the game folder. The right one has DataPC.forge and DataPC_patch_01.forge in it.";
    // Code FOLDER: no right answer to FindAsk. StopNothing follows.
    public const string StopNoGame = "This program can't go on without the game folder.";
    // Code RUNNING: at the start.
    public const string StopRunning = "The game is running. Close it, then start this program again.";
    // Code RUNNING: the game was started while the program was open.
    public const string StopRunningNow = "The game is running. Close it and start this program again.";
    // Code TWICE: at the start, right after StartGameFolder.
    public const string StopTwice = "This program is already open in another window. Use that one, or close it first.";
    // Code BUSY: whenever it reads the game's files (after FoundLooking, AddReading or ConvertLooking), and while a file is changed.
    public static string StopBusy(string file) => $"{file} is in use.\n{StopWait}\nClose the game and its launcher. Then start this program again.\n{StopAgain}\n";
    // In StopBusy, StopDisk, StopFolderWrite, StopCantOpen, StopMeanwhile and StopBusyChanged; and the end of the first four. (Behind the last line break StopNothing or ConvertNothing gets a line of its own.)
    const string StopWait = $"Is {Tool} unpacking or repacking? Then wait until it has finished.";
    const string StopAgain = $"Do you get this message again? Then close {Tool}, but first wait until it has finished unpacking or repacking.";
    // Option 3, code BUSY: after ConvertComparing, a file in the unpacked folder or in a folder made for another slot; or one of the game's two files, when it can't be read any more. ConvertNothing follows.
    public static string StopCantOpen(string file) => $"I couldn't open {file}. Another program may be using it.\n{StopWait}\nThen start this program again.\n{StopAgain}\n";
    // Code MEANWHILE: something else has written one of the game's two files right after this program. Nothing follows: it says itself what to do.
    public static string StopMeanwhile(string file) => $"Another program changed {file} at the same time as this program. Don't play yet.\n{StopWait}\nThen start this program again. It checks the belt slots and tells you what to do.";
    // Code BUSY: one of the game's two files was changed between reading and writing. StopNothing follows, or StopOneDone.
    public static string StopBusyChanged(string file) => $"Something else has just changed {file}.\n{StopWait}\nClose the game and its launcher. Then start this program again.\n";
    // Code ACCESS: options 1, 2, 3 and 5 and after "back", before WritePlan or while a file is changed. StopNothing follows, when it is so.
    public const string StopAccess = "Windows doesn't let this program change your game folder. Close this window, right-click grb-belts.exe and choose \"Run as administrator\".";
    // Code SPACE: the disk the game is on. Options 1, 2, 3 and 5 and after "back", before WritePlan; StopNothing follows. Also while the files for the unpacked folder are made: it stands in FolderFailed then.
    public static string StopSpaceGame(string free, string needed, string missing) => $"There isn't enough free space on the game's disk. This needs {needed}, and only {free} is free. Make at least {missing} more room there, then try again.";
    // Code SPACE: the disk for the backup. After WriteSpace, before BackupCopying. StopNothing follows.
    public static string StopSpaceBackup(string free, string needed, string missing) => $"There isn't enough free space on the backup's disk. This needs {needed}, and only {free} is free. Make at least {missing} more room there, or pick another disk.";
    // Code LINK: at every start. StopNothing follows.
    public static string StopLinkFolder(string folder) => $"The folder {folder} in your game folder is only a link to another place. Put the real one into the game folder.";
    // Code LINK: options 1, 2, 3 and 5 and after "back", before WritePlan. StopNothing follows.
    public static string StopLink(string files, string folder) => $"{files} or the folder {folder} is only a link to another place. Put the real one into the game folder.";
    // Code LINK: options 1, 2, 3 and 5 and after "back", before WritePlan. The file has a second name somewhere else on the disk.
    public static string StopLinkFile(string file) => $"{file} is only a link to a file in another place. Put a real copy into the game folder first.";
    // Code OODLE: the game's version is another one. The first thing after FoundLooking, AddReading or ConvertLooking. StopNothing follows.
    public const string StopVersion = "This program doesn't fit your version of the game. Update the game first. Is it up to date already? Then you need a newer version of this program.";
    // Code OODLE: at the same moment.
    public static string StopNoDll(string file) => $"The game's file {file} isn't in your game folder.\n{StopVerify}\n";
    // At the end of the texts that send the player to verify the files: that takes everything out of the two files.
    const string StopVerify = "Let Ubisoft Connect or Steam verify the game's files. That takes your mods out of the game, and the belt slots too.\nInstall your mods again afterwards. Then start this program again. If you had belt slots, it tells you how to get them back.";
    // Code OODLE: at the same moment.
    public const string StopBadDll = $"Windows couldn't load one of the game's files, though the file itself is fine. A virus scanner may be blocking it. Restart your PC and try again. If that doesn't help, {AskHelpIn}.";
    // Code BACKUP: the input ended at the question for the folder (Ctrl+Z, or a script). StopNothing follows.
    public const string StopNoBackupFolder = "You didn't give a folder for the backup.";
    // Code BACKUP: while the backup was made or compared. The reason is BackupReasonLacks, BackupReasonOlder, BackupReasonWrong, or Windows' own words. StopNothing follows.
    public static string StopBackup(string reason) => $"The backup didn't work: {reason}.";
    // Code WRITE: while a file was changed. StopNothing follows, or StopOneDone at the second file.
    public static string StopWrite(string file) => $"{file} couldn't be changed, so it's back to how it was. Is the disk full? Then make some space and try again.";
    // Code READBACK: the changed file was read again. StopNothing follows, or StopOneDone at the second file.
    public static string StopReadback(string file) => $"{file} didn't come out right, so it's back to how it was. Try again. If it happens again, check your disk.";
    // Code DISK: while the two files were changed. StopHalf, StopNothing or StopOneDone follows.
    public const string StopWriteDisk = "A file couldn't be read or written.";
    // Behind StopWriteDisk, StopBusy or StopAccess, when a file was being changed and couldn't be put back at once.
    public static string StopHalf(string file) => $"The job is only half done. Start this program again before you play. It puts {file} back to how it was.";
    // Behind whatever stopped it at the second of the two files. The number is the option to choose then.
    public static string StopOneDone(string number) => $"Only one of the two game files is done, so don't play yet. Start this program again. When it asks \"What do you want to do?\", type {number}.";
    // Code FORGE: when it reads the game's files (after FoundLooking, AddReading or ConvertLooking). The texts from here to StopColumn come at the same moment, unless they say another one.
    public static string StopNoForge(string file) => $"There's no {file} in your game folder.\n{StopVerify}\n";
    // Code FORGE: one of the game's big files. The steps follow: OddRepacked with ForgeSteps, OddNot with OddSteps, then ForgeElse.
    public static string StopOddForge(string file) => $"{file} is damaged, or it was built in a way this program doesn't know.";
    public const string OddRepacked = $"Have you repacked it with {Tool}? Then do these steps:";
    public const string OddNot = "If you haven't repacked it, the game's files have to be verified. That takes your mods out of the game, and the belt slots too.\nDo these steps:";
    public static readonly string[] OddSteps = ["Let Ubisoft Connect or Steam verify the game's files.", "Install your mods again.", "Start this program again. If you had belt slots, it tells you how to get them back."];
    // Code FORGE: the number of files that is written in the file is higher than what is in it. ForgeSteps and ForgeElse follow.
    public static string StopCounted(string file) => $"{file} says that it has more files in it than it really has. {Tool} versions before 1.3.7 can cause that.\nDo these steps:";
    // The steps for a file that has to be repacked. With another of the game's big files at fault, that one is copied too.
    // unpack: a new unpack is safe. Version 1.3.7 goes by what is in the file and not by the wrong number (read in its code). What it does with a file that is really damaged isn't known.
    public static string[] ForgeSteps(string file, bool unpack) => [
        $"Copy {(file is "DataPC_patch_01.forge" or "DataPC_Resources_patch_01.forge" ? "" : $"{file}, ")}DataPC_patch_01.forge and DataPC_Resources_patch_01.forge from the game folder to another folder.\nIf something goes wrong, copy them back.",
        $"Get {Tool} 1.3.7 or newer.",
        $"Do you put mods into TEAMMATE_Template.data? Then read README.txt, under WHICH VERSION OF {Tool.ToUpperInvariant()}.\nIt says what to do with mod files that have no number in front. If you don't do it, a mod can be gone from your game.",
        $"Is there still a folder {file} in your unpacked folder? Then go on with step 5.\nIf not, {(unpack ? $"unpack {file} again with {Tool} 1.3.7 or newer." : $"stop and {AskHelpIn}.")}",
        $"Repack {file} with {Tool} 1.3.7 or newer.",
        "Start this program again."];
    // Below the steps. StopNothing follows in the same line.
    public const string ForgeElse = $"If that doesn't help, {AskHelpIn}.";
    // Code LIMIT or FORGE: options 1, 2, 3 and 5 and after "back", before WritePlan. StopNothing follows.
    public static string StopTooMany(string file) => $"There are too many files in your {file} for this program. Take some mods out first.";
    // Code LIMIT: one of the game's files would hold too many things.
    public const string StopLimitCount = "One of the game's files would hold more than the game can read. Take some mods out first.";
    // Code LIMIT: one of the game's files would get too large.
    public const string StopLimitSize = "One of the game's files would get bigger than the game can read. Take some mods out first.";
    // Code PF: a check the program makes on its own work.
    public const string StopPreload = $"This program couldn't make one of the game's files the way the game needs it. {AskHelp}";
    // Code DATA: one file inside the game's files. StopNothing follows.
    public static string StopUnreadFile(string forge) => $"This program can't read one of the files in {Whole(forge)}. A mod may have changed it. {StopLastMod}";
    // The end of eight texts.
    const string StopLastMod = $"Take out the mod you installed last and try again, or {AskHelpIn}.";
    // Code DATA: the game's list for loading its files. StopNothing follows.
    public static string StopUnreadForge(string forge) => $"This program can't read a part of your {forge}. A mod may have changed it. {StopLastMod}";
    // Code FORM: what is inside those files. StopNothing follows.
    public const string StopUnreadPart = $"This program can't read a part of your game files. A mod may have changed it. {StopLastMod}";
    // The same, when it is the list of look keys, which some mods replace whole. In the part on the unpacked folder it stands in StopFolder.
    public const string StopLookKeys = "A mod has changed a list in the game. The belt slots need this list, but this program can't use the changed list.";
    // Below StopLookKeys, in very simple English: one step a line, and the program puts the numbers in front. The warning has to stand before the step that deletes: without the
    // only file with that ending, the game has no such list.
    public const string LookKeysDo = "Do these steps to take that mod out:";
    // Step 1.
    public const string LookKeysOpen = $"Open your unpacked folder. In it, open this folder:\n{LookKeysPath}\n(Extracted is there twice: your unpacked folder usually has this name too.)";
    public const string LookKeysPath = @"DataPC_patch_01.forge\Extracted\0_-_Game Bootstrap Settings.data";
    // Step 2.
    public const string LookKeysFind = $"Is this folder not there? Then stop and {AskHelpIn}.\nIs it there? Then look in it for files that end in .TagDictionnaries (the game spells it like that).";
    // Step 3. (Whoever has unpacked the game again with the mod in it has only the mod's file left, and must not delete it.)
    public const string LookKeysElse = $"You should see two files that end in .TagDictionnaries:\n  - The game's file has 0000000000000BD6 in its name.\n  - The mod's file has the mod's name.\nDo you only see the game's file? Then go on with step 5.\nIf you see anything else, stop and {AskHelpIn}.\nDon't delete anything then.";
    // Step 4.
    public const string LookKeysDelete = "Keep the game's file. Delete the mod's file.";
    // Step 5. (A repack of the forge alone would take the old .data.)
    public const string LookKeysData = $"Repack Game Bootstrap Settings.data with {Tool} 1.3.7 or newer.";
    // Steps 6 and 7.
    public const string LookKeysForge = $"Repack DataPC_patch_01.forge with {Tool} 1.3.7 or newer.", LookKeysStart = "Start this program again.";
    // Below the steps; in the part on the unpacked folder the second one, at the very end, because the message can only come back after option 4 or 2.
    public const string LookKeysAgain = $"Do you see this message again after these steps? Then {AskHelpIn}.", LookKeysAgainFolder = $"Do you see this message again after that? Then {AskHelpIn}.";
    // Step 6 in the part on the unpacked folder, where it's the last one: FolderFailedIn or FolderFailedOut goes on. The files for the folder weren't made, so with a repack the game would lose
    // the belts, or get them back.
    public const string LookKeysNoForge = "Don't repack DataPC_patch_01.forge yet.";
    // Code MISSING: a file inside one of the two game files.
    public static string StopMissingFile(string forge) => $"A file is missing from your {forge}.\n{StopVerify}\n";
    // Code UNPACKED: a file is missing in the unpacked folder. It goes into StopFolder as the problem.
    public static string StopMissingInFolder(string forge) => $"The folder {forge} in it isn't complete: a file is missing or can't be read. Your game is fine. Use a complete copy of the folder, or {AskHelpIn}.";
    // Code MISSING: something inside a file. StopNothing follows.
    public const string StopMissingPart = $"Something is missing from one of your files. One of your mods may have replaced it with an incomplete one. {StopLastMod}";
    // Code SOURCE: the game's files that mods seldom change. StopNothing follows.
    public const string StopGameBelts = $"This program can't read the game's own belts.\n{StopVerify}\n";
    // Code OTHERTOOL: belts of another tool are in the game. StopNothing follows.
    public const string StopOtherTool = "Another tool has already added belts to your game. Only one of the two can be in it, so take that tool's belts out first.";
    // Code COLUMN: a mod has taken the one place the belts' colours need. StopNothing follows.
    public const string StopColumn = $"One of your mods and the belt slots can't be in the game together, because both need the same place for their colours. {StopLastMod}";
    // Code PROOF: after AddReading, before WritePlan: the program tries out whether the belts could be taken out again. StopNothing follows.
    public const string StopProof = $"Because of one of your mods, the belt slots couldn't be taken out again later, so this program stops here. {StopLastMod}";
    // Code UNPACKED: the same for the unpacked folder. It goes into StopFolder as the problem.
    public const string StopProofFolder = $"Because of one of the mods in it, the belt slots couldn't be taken out again later. {StopLastMod}";
    // Code UNPACKED: another Stop text goes in as the problem. It stands in FolderFailed.
    public static string StopFolder(string problem) => $"There's a problem in your unpacked folder. {problem}";
    // Code UNPACKED. It stands in FolderFailed.
    public static string StopFolderFile(string details) => $"This program can't read one of the files in your unpacked folder. If it comes from a mod, install that mod again. If that doesn't help, {AskHelpIn}. (Its name is in {details}.)";
    // Code UNPACKED. It stands in FolderFailed.
    public static string StopFolderLarge(string details) => $"One of the files in your unpacked folder is bigger than 2 GB, too big for this program. {AskHelp} (Its name is in {details}.)";
    // Code OUTPUT: while the files for the unpacked folder were made. It stands in FolderFailed.
    public const string StopFolderWrite = $"A file couldn't be read or written.\n{StopWait}\nThen try again.\n{StopAgain}";
    // Code OUTPUT: the folder with the files for the unpacked folder. It stands in FolderFailed.
    public static string StopFolderInUse(string folder) => $"The folder {Whole(folder)} is in use. Close it, or delete it yourself, then try again.";
    // Option 3, code DOWNLOAD: the answer to ConvertPath.
    public static string StopIsFile(string file) => $"'{Whole(file)}' is a file. Unpack the download first, then give the folder you unpacked it to.";
    // Option 3, code DOWNLOAD: the answer to ConvertPath.
    public static string StopNoFolder(string folder) => $"There's no folder '{Whole(folder)}'. Check the path and try again.";
    // Option 3, code DOWNLOAD: after ConvertReading. ConvertNothing follows.
    public static string StopFolderUnread(string folder) => $"{Whole(folder)} can't be read.";
    // Option 3, code DOWNLOAD: after ConvertReading. StopNoBeltZip or StopNoBeltFolder follows, then ConvertNothing.
    public static string StopNoBelt(string folder) => $"This program can't find a belt in {Whole(folder)}.";
    // Instead of StopNoBelt, when all there is are belts this program made ready for a slot.
    public static string StopOnlyMade(string folder) => $"The only belts in {Whole(folder)} are ones this program has made for a slot. Give the folder of the mod you downloaded.";
    // Behind StopNoBelt, when there is a packed file in the folder.
    public const string StopNoBeltZip = "There's a packed file in it, such as a .zip. Unpack that first, then give the folder you unpacked it to.";
    // Behind StopNoBelt.
    public const string StopNoBeltFolder = "Give the download's top folder, the one with everything in it.";
    // Option 3, code DOWNLOAD: after ConvertReading. ConvertNothing follows.
    public const string StopNoVersion = "This program can't use the belt in that download. If you gave the whole unpacked download, ask its author for a version for a belt slot.";
    // Instead of StopNoVersion, when one missing file is the only reason.
    public static string StopMissingBeltFile(string details) => $"This belt needs a file that is missing. It isn't in the folder you gave, and it isn't in your game.\nDid you give the whole download? If not, start again and give the download's top folder.\nIf you did, look for the file where you got the belt. The author may have posted it separately. Another belt mod may have it too.\nDid you find the file? Then copy it into the folder with the belt's other files and start again.\nThe file's number is in {details}.";
    // The same, when it is several files.
    public static string StopMissingBeltFiles(string details) => $"This belt needs files that are missing. They aren't in the folder you gave, and they aren't in your game.\nDid you give the whole download? If not, start again and give the download's top folder.\nIf you did, look for the files where you got the belt. The author may have posted them separately. Another belt mod may have them too.\nDid you find the files? Then copy them into the folder with the belt's other files and start again.\nThe files' numbers are in {details}.";
    // Option 3, code DOWNLOAD: after ConvertReading, PartAsk or ConvertComparing. ConvertNothing follows.
    public const string StopDownloadUnread = "This program can't read the download. Unpack it again and try once more, or ask its author.";
    // Option 3, code DOWNLOAD, after ConvertComparing: more parts than the game's list for one belt holds. ConvertNothing follows.
    public const string StopManyParts = "This belt has too many parts for one slot. Start again and leave some of them out.";
    // Option 3, code DOWNLOAD, after PartAsk: every model of the mod's own was left out. ConvertNothing follows.
    public const string StopNoParts = "Without those parts you'd see nothing of this belt mod. Besides the pistol, keep at least one part that doesn't say \"a part from the game itself\".";
    // Option 3, code DOWNLOAD: after ConvertComparing, when the answer to ColourAsk was yes. ConvertNothing follows.
    public const string StopNoColour = "This belt can't get EDIT COLOR. Start this program again, and press Enter at the question about EDIT COLOR.";
    // Option 3, code DOWNLOAD: after ConvertComparing. ConvertNothing follows.
    public const string StopTwoVersions = $"This version can't be in the game together with another one you have. If the other one is only in the same download, give just the folder of the version you want. If it's in your game, your unpacked folder or another slot, its files have to go first. {AskHelp}";
    // Option 3, code OUTPUT: the answer to OutputAsk. ConvertNothing follows.
    public static string StopNotWholePath(string folder) => $"'{Whole(folder)}' isn't a whole path. It needs the drive letter in front.";
    // Option 3, code OUTPUT: the answer to OutputAsk. ConvertNothing follows.
    public const string StopInDownload = "The new folder can't be in the download's own folder.";
    // Option 3, code OUTPUT: the answer to OutputAsk. ConvertNothing follows.
    public const string StopInGame = "The new folder can't be in the game's folder.";
    // Option 3, code OUTPUT: the answer to OutputAsk. (Code DOWNLOAD, when something got into the folder afterwards.) ConvertNothing follows.
    public static string StopNotEmpty(string folder) => $"{Whole(folder)} isn't empty. Start again and choose a new or an empty folder.";
    // Option 3, code OUTPUT: the answer to OutputAsk. ConvertNothing follows.
    public static string StopNoNewFolder(string folder) => $"Windows can't make the folder {Whole(folder)}. Start again and choose another one.";
    // Option 3, code OUTPUT: while the new files were written.
    public static string StopNotWritten(string folder) => $"The files couldn't be written to {Whole(folder)}. Is the disk full, or is the folder in use?";

    // ================= Small words =================

    // In a list of slots and for the numbers to type: several in a row.
    public static string WordTo(object first, object last) => $"{first} to {last}";
    // In a list of slots, files or folders: the last two. Also two slots in a row anywhere in the list, and a belt's two holsters in PartList.
    public static string WordAnd(string list, string last) => $"{list} and {last}";
    // Between the names of files in StopLink.
    public static string WordOr(string list, string last) => $"{list} or {last}";
    // A list of slots with nothing in it, when only a part of the belts is left.
    public const string WordNone = "none";
    // The tool most players install mods with. Every text of the window and of the HOW TO files that speaks of it takes the name from here.
    public const string Tool = "AnvilToolKit";
    // In NoteTwoFiles, for files that stand in no folder of the download.
    public const string WordTop = "you gave";
    // A belt's part whose name has no word in it.
    public const string WordPart = "part";
    // In the list of versions, when two belts have a menu of their own: in front of a holster, for a belt whose files don't say its name.
    public const string WordBelt = "belt";

    // ================= Names in the game =================

    // The category in GEAR SKINS. The names in this group can only have characters that the game's own texts have. The program also finds its belts by them, so a new name needs a step in the program for players who have the belts already.
    public const string GameCategory = "Belts";
    // The first item. RemoveFirst names it too, and so does README.txt. The menu sorts by name, so another name can change its place.
    public const string GameStandard = "Belt (standard)";
    // The second item. The menu sorts by name, so another name can change its place.
    public const string GameBasic = "Belt Basic";
    // The third item. The menu sorts by name, so another name can change its place.
    public const string GameRaid = "Belt Raid";
    // Each slot. The menu sorts by name, so the number has to stay at the end. It is a part of the new folder's name in option 3 too, so no \ / : * ? " or the like in it.
    public static string GameSlot(string slot) => $"Belt slot {slot}";

    // ================= Names of files and folders =================

    // Beside the files of a belt from option 3. ConvertNext and README.txt name it too. For this whole group: no \ / : * ? " and the like, no line break, and ".txt" stays. A new name needs a step in the program, so that the old file or folder goes at an update.
    public const string FileInstall = "HOW TO INSTALL.txt";
    // Beside the files for the unpacked folder.
    public const string FileCopy = "HOW TO COPY.txt";
    // Beside the files for the unpacked folder, when some there have to go. README.txt names it too.
    public const string FileDelete = "DELETE THESE FILES.txt";
    // In the folder grb-belts in the game folder. README.txt names it too.
    public const string FileDetails = "details.txt";
    // In the folder grb-belts in the game folder: the files for the unpacked folder. README.txt names it too.
    public const string FolderExport = "for your unpacked folder";

    // ================= details.txt: for whoever helps the player =================
    // A report of the last ten runs, the newest first. No path in it but the game folder's: the others stand as the four words below.

    // The first line of each run.
    public static string DetailsTitle(string version, string time) => $"GRB Belts {version}, {time}";
    // Below it.
    public static string DetailsRun(string what) => $"this run: {what}";
    // Behind DetailsRun, when the program was closed at the menu.
    public const string DetailsRunNone = "nothing chosen in the menu";
    // In the place of a path.
    public const string DetailsPathUnpacked = "<the unpacked folder>", DetailsPathBackup = "<the backup's folder>", DetailsPathDownload = "<the download, or a folder made from it>", DetailsPathUser = "<the user's folder>";
    // One of the game's two files as it was found.
    public static string DetailsForge(string file, object bytes, string written, object files, string by, string list, string part) => $"{file}: {bytes} bytes, {files} files, last changed {written}. {by}. {list}. {part}.";
    // In DetailsForge: who has built the file.
    public const string DetailsByTool = "A mod tool has rebuilt it, and this program hasn't written it since", DetailsByGame = "It's in the game's own form, or this program wrote it last";
    // In DetailsForge: where the list of files stands.
    public const string DetailsInPlace = "Its list of files is where every program looks for it", DetailsAtEnd = "Its list of files is at the end, where some other programs don't find it";
    // Behind that: an older version of this program has put the start-up file behind others.
    public const string DetailsBootAtEnd = ", and its start-up file (Game Bootstrap Settings) comes after files that need it, so the game can crash when it starts";
    // In DetailsForge: this program has written the whole file.
    public const string DetailsOwnWhole = "This program wrote the whole file, and nothing else has changed it since";
    // After the write: the belts can still be taken out, but the file won't be the old one to the byte.
    public static string DetailsNoWayBack(string file) => $"{file}: this program couldn't keep what the belt slots replaced in it. You can still take the belt slots out, but the file won't be exactly the one from before.";
    // In DetailsForge: this program's part of the file.
    public static string DetailsOwnPart(object bytes) => $"This program wrote the last {bytes} bytes, and nothing has been written since";
    public const string DetailsWrittenSince = "Something else has changed it since this program did", DetailsNoPart = "This program has no note about it, so it can't tell if it wrote it before";
    // What was found of the belts, and what that means.
    public static string DetailsFound(string state, object things, object items, object tables, object texts, object unlocks, object pictures) => $"The belt slots in the game: {(state == "Intact" ? "all there" : state == "Partial" ? "not all there, or not as they should be" : "not there")}. {things} pieces and entries of theirs found. By kind: {items} records in the item container, {tables} look tables, {texts} names, {unlocks} unlock files, {pictures} models and pictures.";
    // The slots of which the same is to be told, and that. Without "there", a slot isn't in the game, but was after the last run.
    public static string DetailsSlots(string slots, string what) => $"Slot {slots}: {what}.";
    public static string DetailsSlot(bool there, string? name, string? found, string? table, bool item, bool tile, bool other) => $"{(there ? "in the game" : "not in the game, but it was after this program's last change")}, {(name is null ? "with its usual name" : $"called '{name}'")}{(found == name ? "" : found is null ? ", but the game doesn't have that name" : $", but in the game it's called '{found}'")}. {(table is null ? "No belt mod" : table == "" ? "It has a belt mod that this program can't read" : $"It has a belt mod, which uses {table}")}{(item ? ". A mod has changed its item" : "")}{(tile ? ". A mod has given it a picture" : "")}{(other ? ". A mod uses its picture for something else" : "")}";
    // What decides whether slots get rows of their own in the list of skeleton parts.
    public static string DetailsHolster(bool games, string others) => $"The game's list of skeleton parts for every character {(games ? "has the game's holster" : "doesn't have the game's holster, so a mod has taken it out")}.{(others == "" ? "" : $" Another holster in it: {others}.")}";
    // The file the belts' colours hang on.
    public static string DetailsCarrierIs(string what) => $"The file for the belts' colours in DataPC_patch_01.forge: {what}.";
    public const string DetailsCarrierNone = "not there", DetailsCarrierOwn = "this program's own copy", DetailsCarrierMod = "a mod's file, which the belts' colours go into";
    // The unpacked folder: each of the two folders in it.
    public static string DetailsUnpacked(string forge, object files, object beaten) => $"{forge} in the unpacked folder: a repack uses {files} files and leaves out {beaten}, mostly because files with a lower number replace them.";
    public static string DetailsNotUnpacked(string forge) => $"The unpacked folder has no files of {forge}.";
    // Option 3: a skeleton part of the belt couldn't get a number of its own, because a file that belongs to it can't be copied.
    public const string DetailsNumberKept = "A skeleton part of the belt keeps its number, because a file that belongs to it can't be copied.";
    // Beside ModsGone, TwiceOnly and TwiceOther: every name.
    public static string DetailsMods(string file, string names) => $"The other mods' changes that the window told you about, in {file}: {names}";
    // A file in it that is unpacked further.
    public static string DetailsFurther(string folder, object records, bool counts) => $"Also unpacked: {folder}, {records} files.{(counts ? "" : " It's from an older unpack.")}";
    // What was found of the belts there, and what was made for it.
    public static string DetailsFolderFound(object things, object fresh, object replaced, object gone) => $"The belt slots in the unpacked folder: {things} pieces and entries of theirs found. Made for it: {fresh} new files to copy, and {replaced} that replace old ones. To delete: {gone} files.";
    // The check after copying, and the look at the next start.
    public static string DetailsArrived(object missing, object left) => $"The files that were made for the unpacked folder: {missing} not there as they were made, {left} still to delete.";
    // What the run has changed in the game's files.
    public static string DetailsWritten(string slots) => $"The game's files were changed. These belt slots are in: {slots}.";
    public const string DetailsRight = "The game's files were changed: only the order and the lists of the two files are put right. Nothing was taken out or added.";
    public static string DetailsTakenOut(bool same) => $"The game's files were changed: the belt slots are out. The two files are {(same ? "exactly those from before the belt slots" : "not exactly those from before the belt slots, because something else has changed them since or this program's notes on them are gone")}.";
    // Option 3: the files are written.
    public static string DetailsMade(object files) => $"The belt mod is ready for its slot: {files} files.";
    // Option 3: what was chosen.
    public static string DetailsChosen(string name, string slot, string without, bool own, bool vest) => $"Chosen: '{name}' for {slot}{(without == "" ? "" : $", without {without}")}. In the mod's own files, {(own ? "EDIT COLOR changes its colour" : vest ? "it takes the vest's colour" : "its colours are fixed")}.";
    // Option 3: where each version comes from, also when there is only one: the item's table that the mod has changed, and the names of its parts in the mod's files.
    public static string DetailsVersion(object number, string table, string parts) => $"Version {number}, from {table}: {parts}";
    // Option 3: the names that the parts in PartList have in the mod's files, in the same order.
    public static string DetailsParts(string parts) => $"The parts in the window's list, in the same order: {parts}";
    // Option 3, beside NoteInstalled.
    public static string DetailsInstalled(string files) => $"Not in the folder you gave, so taken from your game: {files}";
    // Option 3, beside NoteTwoFiles.
    public static string DetailsTwoFiles(string used, string other) => $"Two different files for one part: {used} is used, {other} isn't.";
    // Option 3: something in the download that couldn't be used. The reason is one of the Left texts below.
    public static string DetailsLeftOut(string reason) => $"Left out: {reason}";
    // Behind DetailsLeftOut in option 3; a line of its own for a file in the unpacked folder. The reason is LeftNoRecords, LeftNoTable, or technical.
    public static string LeftUnread(string file, string reason) => $"{file} can't be read: {reason}";
    // Behind DetailsLeftOut. The reason is one of the texts below, or technical.
    public static string LeftTable(string table, string reason) => $"{table}: {reason}";
    // A reason in LeftTable.
    public const string LeftSeveralRows = "it has several rows for one body (male or female), so this program can't tell which one the game uses";
    // A reason in LeftTable.
    public static string LeftOddRows(object count) => $"this program can't read {count} of its rows";
    // A reason in LeftTable.
    public static string LeftMaterials(string models) => $"it only brings materials for other models ({models})";
    // A reason in LeftTable.
    public const string LeftCircle = "its tables name each other in a circle or in too long a chain";
    // A reason in LeftTable.
    public static string LeftTableRows(string table, object count) => $"it names the table '{table}', where {count} rows could be the right one, so this program can't tell which one the game uses";
    // Behind DetailsLeftOut, one for each file that is missing. The places are tables, VersionRow or VersionRows.
    public static string LeftMissing(object count, bool skeleton, string id, string places) => $"{(count is 1 ? "1 version of this belt needs" : $"{count} versions of this belt need")} a {(skeleton ? "skeleton part" : "model")} ({id}) that isn't in the folder you gave or in your game: {places}. If you didn't give the whole download, start again with its top folder.";
    // A reason in LeftTable.
    public static string LeftHolsters(object count, string names) => $"it has {count} pistol holsters ({names}), so this program can't tell which one to use";
    // A reason in LeftTable.
    public static string LeftSkeleton(string part) => $"the skeleton part '{part}' is built in a way this program doesn't know";
    // A reason in LeftTable.
    public static string LeftDifferent(string file) => $"the download has different files for the same thing ('{file}'), so start again and give the folder of just one version";
    // A reason in LeftUnread.
    public const string LeftNoRecords = "it has no table of records";
    // A reason in LeftUnread.
    public const string LeftNoTable = "it isn't a look table";
    // Option 3, beside NotePartMissing.
    public static string DetailsNoTable(string file, string id) => $"{file} needs a table that this program can't find: {id}";
    // Option 3: what the download put the belt on before.
    public static string DetailsEmptyTable(string table) => $"The mod also uses the table '{table}', which has no model in it. That's probably the item the belt was on, like an eye colour or a face paint.";
    // What it finds: a slot whose belt mod names a model that isn't there.
    public static string DetailsNoModel(string slot, string id) => $"The belt mod in slot {slot} needs a model that isn't in the game's files: {id}";
    // What it finds: a slot whose belt mod names a skeleton part that isn't there.
    public static string DetailsNoSkeleton(string slot, string id) => $"The belt mod in slot {slot} needs a skeleton part that isn't in the game's files: {id}";
    // Beside NoteNoNames: why the texts of that language couldn't be changed. Beside NoteOldFolder: one of the Stop texts. The reason is technical, or ends so.
    public static string DetailsReason(string file, string reason) => $"{file}: {reason}";
    // Adding: a file in the game that this program can do without.
    public static string DetailsUnread(string file, string id) => $"This program can't read '{file}' ({id}), so it leaves it alone.";
    // Adding: the slot has no picture of its own then.
    public static string DetailsPicture(string slot) => $"A mod uses the picture of slot {slot} for something else. So this program leaves it alone, also when you take the belt slots out.";
    // Adding, beside NoteMarkedBelts. The reason is technical.
    public static string DetailsUnlock(string reason) => $"The belts have no unlock records: {reason}";
    // Adding, beside NoteVests.
    public static string DetailsGear(string names) => $"The belts may not show with this gear, because this program can't add them to its lists: {names}";
    // Adding: one of the vests' colours.
    public static string DetailsColour(string colour) => $"The belts don't have the colour '{colour}', because it's missing or changed in the game's files.";
    // Your unpacked folder, beside NoteUnlike.
    public static string DetailsUnlike(object count, string forge) => $"Files of {forge} that aren't the same in the unpacked folder and in the game: {count}";
    // Your unpacked folder: the list that NotePairs and NotePairsOne speak of.
    public static string DetailsPair(string first, string second) => $"These two have the same number: {first} and {second}";
    // Your unpacked folder: the list that NotePairNeeded and NotePairsNeeded speak of.
    public static string DetailsPairNeeded(string first, string second) => $"This file is there twice, and the belt slots need one of the two: {first} and {second}";
    // Your unpacked folder, beside NoteNotWhole.
    public static string DetailsNotWhole(string folder) => $"This folder isn't complete: {folder}";
    // Beside NoteWrongFolder and NoteWrongFolderFirst.
    public static string DetailsWrongFolder(string wrong, string right) => $"A mod's files are in a folder with the wrong number: {wrong}. The right one is {right}.";
    // Your unpacked folder, beside NoteOldFolder and NoteOldFolderThere.
    public static string DetailsOldFolder(string folder, string file) => $"This folder is from an older unpack: {folder}. The file that counts now is {file}.";
    // Your unpacked folder: a mod brings a list of its own for loading the game's files.
    public static string DetailsTables(string forge, object count) => $"The unpacked folder has {count} preload tables (.PrefetchInfo) for {forge}. Mod tools put them together, but this program only reads the first.";
    // Your unpacked folder: files without a number in a file that is unpacked further.
    public static string DetailsUnnumbered(object count, string folder) => $"{count} files in {folder} have no number in front. Mod tools put them last, after the belt slots' files.";
    // What it finds, when the belts are only partly there: a file inside the game's files.
    public static string DetailsDifferent(string file, object missing, object different) => $"'{file}': {missing} records missing, {different} different";
    // The same: a whole file is missing.
    public static string DetailsMissing(string file) => $"{file} is missing";
    // The same: a name for DetailsMissing. Not met at present: StopMissingFile comes first.
    public const string DetailsItems = "The item container";
    // The same: a name for DetailsMissing. Not met at present: StopMissingFile comes first.
    public const string DetailsKeys = "The look keys";
    // The same: a name for DetailsMissing. Not met at present: StopMissingFile comes first.
    public const string DetailsEnglish = "The English text file";
    // The same: a name for DetailsMissing.
    public const string DetailsCarrier = "The file for the belts' colours";
    // The same.
    public static string DetailsPlace(string file) => $"'{file}': the belts' records are in a place where the game doesn't find their names";
    // The same: an older version of this program has left the list of files at the forge's end, where programs that add preload keys for mods don't look.
    public static string DetailsListPlace(string forge) => $"{forge}: its list of files is at the end, where some other programs don't find it";
    // The same: an older version of this program has put the game's start-up file at the forge's end. The game reads other files before it then, and can crash.
    public static string DetailsBootLast(string forge) => $"{forge}: 'Game Bootstrap Settings' comes after files that need it, so the game can crash when it starts";
    // The same.
    public static string DetailsModels(string forge, object different, object count) => $"{forge}: {different} of the belts' {count} models and pictures are missing or different";
    // The same.
    public static string DetailsUnlocks(string forge, object different, object count) => $"{forge}: {different} of the belts' {count} unlock records are missing or different";
    // The same.
    public static string DetailsPreload(string forge) => $"{forge}: the belts' rows in its preload table are missing or different";
}

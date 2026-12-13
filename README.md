# ERSM · Elden Ring Save Manager

ERSM shows all ten character slots, creates verified backups and archives character checkpoints for the Windows Steam edition of Elden Ring. It leaves live saves and the game's own backups unchanged.

## Using the dashboard

Start `ERSM.exe` with the .NET 10 Desktop Runtime installed. Keep the executable and the files in its publish folder together.

- Select a Steam ID in **Save sources**. ERSM scans `%APPDATA%\EldenRing` for numbered account folders containing `ER0000.sl2` and initially displays the most recently modified readable save.
- Choose **Open save** (Ctrl+O) to inspect a separate `.sl2` file or `.bak` copy. The local selection lasts for this session.
- Choose **Refresh** (F5) to rescan accounts and reload the roster. If the file is busy or changes while loading, wait for the game and Steam to finish saving and try again.

**Checksums valid** means all twelve PC save entries match their stored checksums. This does not guarantee the game can load a character. The parser reads the load-screen summaries described in the [community save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/). Modded and console formats are outside the current scope.

Full-save exports suggest the selected Steam save's filename, usually `ER0000.sl2`. Choose a separate folder outside the game and ERSM storage folders. If that filename already exists there, choose another folder or edit the name. ERSM never overwrites an existing file.

## Verified backups

Select a Steam profile and choose **Back up now**. ERSM verifies the account, checksums and SHA-256 before saving a full copy under `%LOCALAPPDATA%\ERSM\<SteamID>\`. Repeated manual backups create separate history entries and share identical snapshot data. Files opened through **Open save** can supply checkpoints and are never enrolled in automatic backups.

Choose **Backups** to check the stored copies, see the roster and disk use, or **Export copy** to a new file outside the game folder. Export verifies the bytes again and never replaces an existing file. Use another drive for protection against drive failure. A verified backup does not prove in-game compatibility.

## Character library

Choose **Save checkpoint** beside an occupied slot. Enter a label and optional notes. To archive an older version, use **Open save** with a compatible PC save or select a verified entry in **Backups** and choose **Save checkpoint**. Check the Steam ID and slot before saving. If the source changed, refresh and select it again.

Open **Character library** to search names, labels and notes or filter by Steam account. Select a checkpoint and choose **Compare versions** to keep it on the left while you select another on the right. Each checkpoint has its own ID, even when names and labels repeat.

The library can hold more than ten characters. Each checkpoint retains the **entire save** under its original account, including other characters. Identical snapshots share storage. Checkpoints do not expire with automatic backups. Labels and notes stay in the library.

## Restore or duplicate on a copy

1. Close Elden Ring and wait for Steam Cloud to finish. On the dashboard, select the Steam account whose current save will form the basis of the copy. Files opened through **Open save** cannot be destinations.
2. Open **Character library**, select a checkpoint from that account and choose **Restore or duplicate**. End any side-by-side library comparison first.
3. Review the destination and incoming character. Use the suggested empty slot to duplicate a character, or choose an occupied slot to restore a checkpoint there. A full roster requires an explicit selection.
4. Confirm the slot and choose **Export new save**. Pick a new `.sl2` file outside the game and ERSM storage folders. The exported file contains the entire current save with the selected slot changed. Use **Open save** to check the resulting roster.

ERSM verifies a full backup of the current save and archives an occupied destination in the library before publishing the copy. Both are protected from cleanup and can remain after a failed export. If the current save changes during preview, start again with a fresh preview.

**Experimental, version 260 only.** The current save and checkpoint must match the selected account. ERSM checks the selected slot versions and looks for the observed version 260 account marker. This is a limited compatibility check. In-game loading and DLC compatibility have not been tested. ERSM never installs the exported copy or replaces a live save.

## Copy directly from a save

1. Close Elden Ring and wait for Steam Cloud to finish. Select the destination Steam profile on the dashboard. Choose **Copy character** beside an occupied slot or **Copy here** beside an empty one.
2. Use **This save** to duplicate a character or **Other save** to read a `.sl2` or `.bak` from the same account. Both saves must be version 260. Check the source filename, Steam ID and modification time. Hover over the filename for the full path.
3. Select an occupied source and review the two rosters. **Copy character** suggests the first empty destination. A full roster requires an explicit choice. Matching slot numbers are allowed across different saves.
4. For an occupied destination, confirm replacement separately. Confirm the copy and choose **Export new save**. Pick a new `.sl2` outside the game and ERSM storage folders.

ERSM leaves both inputs unchanged. It verifies a full backup of the destination and saves any displaced character in **Character library** under **Before copy**. Use **Restore or duplicate** to recover that version. If either input changes, refresh the dashboard and start again. In-game and DLC compatibility remain unverified.

## Preview deletion and prepare recovery

On a version 260 Steam roster, choose the trash icon beside an occupied slot to open **Deletion preview**. Check the slot number, character, level and playtime against the proposed roster. ERSM warns when this is the last character. **Deletion is disabled.** This preview cannot remove a character or export a changed save.

To prepare recovery, close the game, wait for Steam Cloud, check the confirmation and choose **Create backup and checkpoint**. ERSM verifies a full backup and a protected **Before deletion** checkpoint. Both records share the original snapshot and survive automatic cleanup. A failed attempt may leave protective records behind. Choose **Character library** and **Restore or duplicate** to export the checkpoint into a compatible save copy.

## Swap slots on a copy

Select a version 260 Steam save on the dashboard. Drag a character row onto another character to exchange their slots, or onto an empty slot to move the character. Hold near the top or bottom of the roster to scroll. Press **Esc** or release outside the roster to cancel. You can also choose **Swap slots** and pick the two slots with the keyboard.

Dropping opens a preview with both slots selected. Review where each character will end up, close the game, wait for Steam Cloud, confirm both slots and choose **Export new save**.

ERSM protects the current file with one full backup. The new copy exchanges the two complete entries, including an existing empty slot if selected. No character is deleted. Use **Save checkpoint** to archive a character without changing the roster.

## Export or import one character

In **Character library**, select a version 260 checkpoint and choose **Export character**. The new `.ersmchar` file contains that character's full slot, load-screen profile, Steam ID, source slot number and format metadata. It excludes other slots, global settings, regulation data, checkpoint labels and notes. Treat the file as private.

To bring the character back, select a version 260 Steam save for the **same account** on the dashboard. Open **Character library** and choose **Import character**. You can import into an empty library without the original backup history. Review the destination slot and follow the same confirmation and **Export new save** steps as a checkpoint restore. An occupied destination is archived first. Import creates a separate full save and leaves the original unchanged.

ERSM accepts its own version 1 packages. It checks the file size, format, account, slot version, slot checksum and package SHA-256. These checks detect corruption but cannot authenticate the author. Use packages you trust. In-game and DLC compatibility remain unverified.

## Automatic backups

Open **Backups**, select **Auto backups** and choose **Apply** for each Steam account you want to monitor. Leave ERSM open. It checks for changed content on enable and startup, every five minutes while playing, and twice after a confirmed game exit. Closing ERSM stops monitoring. Use **Retry** after a failure.

The interval and retention limit are adjustable per account. The default keeps the newest 30 automatic versions. Cleanup runs only after a successful new automatic capture and stops if the index is unreadable. Manual backups and protected records never count toward the limit. Disabling the schedule keeps existing history.

## Recovery preview

Choose a verified entry in **Backups**, then **Preview recovery** to compare the current save with all ten backed-up slots. Whole-save replacement would affect every character and shared settings. The preview shows the backup date in local time. **Export copy** creates a separate verified file.

If the live save is missing, its account remains available through backup history. If the current file fails validation, preview preserves its raw bytes under the account's `unverified` folder. These copies are excluded from verified history and automatic cleanup.

**Live replacement and undo are disabled.** The replacement procedure has only been exercised against disposable synthetic files. No game build, save version or DLC configuration has passed in-game recovery checks.

## Development

Use Windows and the .NET 10 SDK. From the repository root, run the following commands in PowerShell.

~~~powershell
dotnet build ERSM.slnx -c Release
dotnet test ERSM.slnx -c Release --no-build
dotnet run --project src/Ersm.Desktop -c Release --no-build
~~~

To create the local framework-dependent build, run the following command.

~~~powershell
dotnet publish src/Ersm.Desktop -c Release -o artifacts/ERSM
~~~

The automated tests create temporary synthetic saves. See [CHANGELOG.md](CHANGELOG.md) for completed changes, [PLAN.md](PLAN.md) for upcoming milestones and [AGENTS.md](AGENTS.md) for the commit workflow.

### Compare a disposable in-game deletion

Use two stable copies of a version 260 Steam save from the same account, captured immediately before and after a single in-game deletion. Supply the original slot number, even when two characters have the same name. Keep personal saves out of the repository.

~~~powershell
dotnet run --project tools/Ersm.CompareDeletion -c Release -- before.sl2 after.sl2 03
~~~

The tool reads both files without modifying them. It checks all entry checksums, verifies that the selected slot went from occupied to empty and reports changes to the entry, load-screen profile and checksums. Offsets are absolute. Exit code 0 means all other bytes matched, 1 means the pair could not be verified and 2 means other bytes changed. Record the game build, DLC configuration and results separately for a multi-character roster and the last character. A matching comparison alone cannot establish that a slot can be loaded, reused or restored.

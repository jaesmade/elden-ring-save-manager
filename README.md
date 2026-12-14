# ERSM · Elden Ring Save Editor

ERSM edits character rosters in Windows Steam saves. Copy, move, swap, delete, import or export characters. Apply a roster edit to the selected Steam save or export a separate file.

**Experimental.** ERSM edits PC save version 260 and can [migrate a v251 character](#migrate-a-v251-character) into it. The editor checks the Steam account, save layout, selected slot versions and entry checksums. Use disposable offline saves. Other readable versions are view-only. Console and modded formats are outside the current scope.

## Open a save

Start `ERSM.exe` with the .NET 10 Desktop Runtime installed. Keep the files in its publish folder together.

- Select a Steam account under **Save sources**. ERSM scans `%APPDATA%\EldenRing` for numbered account folders containing `ER0000.sl2`.
- Choose **Open save** (Ctrl+O) to work on a local `.sl2` or `.bak` file, including a previous export.
- Choose **Refresh** (F5) to rescan and reload the roster. If a file changes after preview, refresh and review the edit again.

**Checksums valid** means all twelve PC save entries match their stored checksums. The roster uses the load-screen summaries described in the [community save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/).

## Edit the roster

Close Elden Ring and wait for Steam Cloud to finish. **Keep your own copy of `ER0000.sl2` outside the game folder before testing.** ERSM has no undo. Check the filename, account and slot numbers, especially when names repeat.

| Action | How to use it |
| --- | --- |
| Copy | Choose **Copy character** or **Copy here**. Pick **This save** or select **Other save** for another v260 save from the same Steam account. Choose the source and destination and review both rosters. |
| Migrate | Select the v260 destination and choose **Copy here**. Choose **Use v251 save** or open the older save with **Other save**. |
| Move or swap | Drag a character onto an empty slot to move it or onto another character to swap them. Press Esc to cancel. **Swap slots** provides the same choices by keyboard. |
| Export a character | Choose **Export…** beside a character to write a new `.ersmchar` package. It contains that slot, its load-screen profile, Steam ID and format metadata. Keep it private. |
| Import a character | Choose **Import character** and open a trusted version 1 `.ersmchar` package from the same account. Review the proposed slot. Package checksums detect corruption but cannot authenticate the author. |
| Delete | Choose the trash icon, review the proposed roster and confirm the character and slot. Experimental deletion marks the slot empty and keeps the inactive character data and profile. Loading, slot reuse and deleting the last character are unverified in game. |

Copies and imports suggest an empty slot when available. A full roster requires an explicit choice. Confirm any replacement separately.

- **Apply to Steam save** is available when you select the Steam account in **Save sources**. Check the exact path and edit in the final prompt. **Yes** replaces that account's `ER0000.sl2` in place. Close the dialog to refresh the roster. ERSM leaves the game's `.bak` alone.
- **Export new save** writes a separate file. Choose an unused `.sl2` filename outside the EldenRing directory. Files opened through **Open save** always use this mode.

If ERSM reports a verification failure after replacement, close the dialog, avoid launching the game and inspect the indicated `.previous` file and the current save. A successful edit removes the temporary previous file.

### Migrate a v251 character

1. Back up the v260 save outside the game folder. Select that save under **Save sources** and choose **Copy here** on an empty slot. For a full roster, choose **Copy character** and select the destination to replace.
2. Choose **Use v251 save** when ERSM detects a single v251 source, or **Other save** to browse for a v251 `.sl2` or `.bak`. Steam saves are under `%APPDATA%\EldenRing\<Steam ID>`. Hover over unavailable characters to see why ERSM skipped them. A v251 file can still contain v210 characters.
3. Select the source character and check both slot numbers. For transfers between two accounts you own, verify the two Steam IDs and explicitly approve changing the copied character's owner. Replacing a character requires another confirmation.
4. Choose **Export new save** or **Apply to Steam save**. ERSM leaves the source untouched and keeps the destination at v260. It preserves the copied character's v251 data and version history for the game to upgrade.
5. Test offline with the required DLC. Load the character, save, quit and reload. Check progress and an untouched slot. In-game migration and DLC compatibility are unverified.

Only v251 to v260 migration supports changing accounts. Downgrades are unsupported. Until the game saves the character in v260 format, you can move, delete or replace the migrated slot. Regular copying and `.ersmchar` export require a v260 character.

## Upgrading from earlier builds

ERSM no longer schedules or creates backups, saves checkpoints, manages retention or provides recovery. Existing files under `%LOCALAPPDATA%\ERSM` are left untouched. You can open an existing full `.sl2` file directly. The editor does not read the old history or checkpoint labels.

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

The tool reads both files without modifying them. It checks all entry checksums, verifies that the selected slot went from occupied to empty and reports changes to the entry, load-screen profile and checksums. Offsets are absolute. Exit code 0 means all other bytes matched, 1 means the pair could not be verified and 2 means other bytes changed. Record the game build, DLC configuration and results separately for a multi-character roster and the last character. A matching comparison alone cannot establish that a slot can be loaded, reused or saved again.

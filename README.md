# ERSM · Elden Ring Save Editor

ERSM edits character rosters in Windows Steam saves. Copy characters, move or swap slots, and import or export individual characters. Each edit produces a new file. ERSM leaves the original save and the game's own files unchanged.

**Experimental, save version 260 only.** The editor checks the Steam account, save layout, selected slot versions and entry checksums. In-game loading and DLC compatibility remain unverified. Use disposable offline saves. Other readable versions can be viewed. Console and modded formats are outside the current scope.

## Open a save

Start `ERSM.exe` with the .NET 10 Desktop Runtime installed. Keep the files in its publish folder together.

- Select a Steam account under **Save sources**. ERSM scans `%APPDATA%\EldenRing` for numbered account folders containing `ER0000.sl2`.
- Choose **Open save** (Ctrl+O) to work on a local `.sl2` or `.bak` file, including a previous export.
- Choose **Refresh** (F5) to rescan and reload the roster. If a file changes after preview, refresh and review the edit again.

**Checksums valid** means all twelve PC save entries match their stored checksums. The roster uses the load-screen summaries described in the [community save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/).

## Edit the roster

Close Elden Ring and wait for Steam Cloud to finish. Check the filename, account and slot numbers, especially when names repeat.

| Action | How to use it |
| --- | --- |
| Copy | Choose **Copy character** or **Copy here**. Pick **This save** or select **Other save** from the same Steam account. Choose the source and destination and review both rosters. |
| Move or swap | Drag a character onto an empty slot to move it or onto another character to swap them. Press Esc to cancel. **Swap slots** provides the same choices by keyboard. |
| Export a character | Choose **Export…** beside a character to write a new `.ersmchar` package. It contains that slot, its load-screen profile, Steam ID and format metadata. Keep it private. |
| Import a character | Choose **Import character** and open a trusted version 1 `.ersmchar` package from the same account. Review the proposed slot. Package checksums detect corruption but cannot authenticate the author. |
| Preview deletion | Choose the trash icon beside an occupied slot to see the proposed roster. Deletion is preview-only while in-game validation is pending. |

Copies and imports suggest an empty slot when available. A full roster requires an explicit choice. Confirm any replacement separately. Choose **Export new save** and select an unused `.sl2` filename outside the EldenRing save directory. Open the exported file to check the result or continue editing. ERSM never installs the export or overwrites an existing file.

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

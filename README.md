# ERSM · Elden Ring Save Manager

ERSM shows all ten character slots and creates verified backups for the Windows Steam edition of Elden Ring. It leaves live saves and the game's own backups unchanged.

## Using the dashboard

Start `ERSM.exe` with the .NET 10 Desktop Runtime installed. Keep the executable and the files in its publish folder together.

- Select a Steam ID in **Save sources**. ERSM scans `%APPDATA%\EldenRing` for numbered account folders containing `ER0000.sl2` and initially displays the most recently modified readable save.
- Choose **Open save** (Ctrl+O) to inspect a separate `.sl2` file or `.bak` copy. The local selection lasts for this session.
- Choose **Refresh** (F5) to rescan accounts and reload the roster. If the file is busy or changes while loading, wait for the game and Steam to finish saving and try again.

**Checksums valid** means all twelve PC save entries match their stored checksums. This does not guarantee the game can load a character. The parser reads the load-screen summaries described in the [community save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/). Modded and console formats are outside the current scope.

## Verified backups

Select a Steam profile and choose **Back up now**. ERSM verifies the account, checksums and SHA-256 before saving a full copy under `%LOCALAPPDATA%\ERSM\<SteamID>\`. Repeated manual backups create separate history entries and share identical snapshot data. Files opened through **Open save** are for inspection only.

Choose **Backups** to check the stored copies, see the roster and disk use, or **Export copy** to a new file outside the game folder. Export verifies the bytes again and never replaces an existing file. Use another drive for protection against drive failure. A verified backup does not prove in-game compatibility.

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

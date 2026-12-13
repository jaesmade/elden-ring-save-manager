# ERSM · Elden Ring Save Manager

**First release** — A Windows desktop app for managing individual characters in the Steam edition of Elden Ring.

**The test that matters** — Save a checkpoint for Mira before a boss fight. Play several hours on Rowan. Restore Mira to the checkpoint. Rowan keeps every minute of progress, and Mira's newer version remains available in the library.

## Player workflow

1. **Choose a profile.** Look for `%APPDATA%\EldenRing\<SteamID>\ER0000.sl2`. If multiple accounts exist, show each account and its character list. Let the player browse to a local copy for inspection. Never guess which account to modify.
2. **Browse the roster.** Show all ten numbered slots in game order, including empty slots. Display name, level and playtime. Keep the selected account, game status and last verified backup visible.
3. **Save a checkpoint.** Select a character, enter a label such as *Before the final boss*, and optionally add notes. This action only reads the game save. The player can keep more than ten characters in the local library.
4. **Restore or duplicate.** Choose a checkpoint or a current character. Offer an empty slot first. Show the source and destination side by side. When all slots are full, require the player to select a character to archive and replace, or cancel. Never preselect an occupied slot.
5. **Review and apply.** Show which slot will change and which character will be archived. Preserve the outgoing character and a complete recovery copy before committing. After verification, show the updated roster and an undo action.

### Example confirmation

| | Current slot 03 | Incoming checkpoint |
|---|---|---|
| Character | Mira | Mira |
| Level | 142 | 128 |
| Playtime | 93 h 12 m | 81 h 04 m |
| Library entry | Automatically archive before replacement | Before the final boss |

**Replace slot 03** · **Choose another slot** · **Cancel**

Show the other nine slots as unchanged. Names can repeat and slots can be reused. Always identify the exact source checkpoint and destination slot.

## Release scope

| Screen | First release |
|---|---|
| Characters | Inspect the active roster, create a checkpoint, duplicate into an empty slot and archive a character before replacing it. |
| Library | Search by name or label, filter by account, compare versions and restore one character. Open a compatible older save as a read-only source and extract a selected character. |
| Recovery | Review operation history, undo the last change when safe and recover an entire save through a separate confirmation that lists every affected slot. |

Start with unmodified Windows Steam saves belonging to the same account and tested save versions. Defer slot reordering, standalone character exchange files, modded formats, account transfers and attribute or inventory editing. Library labels never rename characters in the game.

## Implementation

Use **C# and .NET 10 with WPF** for a local Windows app. The SDK is already present in the development environment. Keep the save reader and writer independent of the UI so tests can run against disposable files. No web service or Steam login is needed.

### Save data and checkpoints

- The PC save contains ten character entries, shared profile data in `USER_DATA_10` and regulation data in `USER_DATA_11`. The [community format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/) describes the occupied flags, load-screen summaries and entry checksums. Treat these details as version-specific and verify them against sample saves.
- Read occupancy from the active flags. An inactive slot can contain leftover bytes. Validate the container, entry bounds, checksums, account identity and supported versions before permitting changes.
- Store immutable copies under `%LOCALAPPDATA%\ERSM\<SteamID>\`, outside the [game save directory](https://elden-ring-save-manager.readthedocs.io/en/stable/user-guide/installation/). Address each full snapshot by SHA-256. A checkpoint is a small JSON record with an ID, snapshot hash, source slot, account, format version, name, level, playtime, UTC timestamp, label and notes. Identical snapshots share storage.
- Explain that a checkpoint retains the full source file locally. Restore only the selected character from it. Show disk use and protect every snapshot referenced by a checkpoint or pending recovery. Leave the game's own `.bak` file alone.

### How to change one slot

1. Require the game to be closed. Ask the player to wait for Steam Cloud to finish syncing. If the file is locked, changing, unsupported or from a different account, stop and explain why. Do not assume the app can verify cloud status. Link to [Steam's conflict guidance](https://help.steampowered.com/en/faqs/view/68D2-35AB-09A9-7678).
2. Read the current save and source snapshot. Verify both. Record the current file hash for the preview. After confirmation, create and verify a full recovery snapshot and, for an occupied target, a named checkpoint for the outgoing character. Abort on any backup failure.
3. Build a temporary file beside the live save **from the current file**. Copy the selected character into the destination, update its active flag and matching load-screen summary, and recompute the affected format checksums. Preserve all other profiles, settings and regulation data. See the [reference character operations](https://elden-ring-save-manager.readthedocs.io/en/stable/user-guide/character-management/).
4. Reopen the staged file. Verify the incoming character, all checksums and a byte comparison that permits differences only in the destination entry, its profile, its active flag and affected checksums. Reject anything else.
5. Record a pending operation with pre-change and expected output hashes. Recheck the game state and live file hash immediately before Windows file replacement. Cancel on changes and refresh the preview. Retain the displaced file, verify the installed result and mark the operation complete.
6. On restart after an interruption, compare the live file against both recorded hashes. If neither matches, preserve all copies and offer recovery. Never overwrite an unexpected newer save automatically.

**Undo** is available directly only while the live hash still matches the recorded result. If the player has played since then, offer to recover the previous character through the normal slot preview. Keep full-file recovery separate, warn that it affects every character and preserve the current file first.

## Build order and release checks

| Milestone | Demonstration required |
|---|---|
| 1. Read-only roster | Match slot numbers, Unicode names, levels, playtimes and gaps against the game's Load Game screen. Test multiple accounts, repeated names, inactive slots and a full roster. Opening a save leaves its hash unchanged. |
| 2. Character library | Checkpoint two characters from the same save, restart the app and retrieve either one from a single stored snapshot. Detect damaged snapshots and reject incompatible sources. |
| 3. Slot writer on copies | Duplicate into an empty slot and replace an occupied slot. Pass the Mira and Rowan test. Compare every untouched byte and verify the outgoing character can be restored. |
| 4. Recovery and live integration | Simulate disk exhaustion, a locked file, concurrent changes, failed replacement and interruption before and after replacement. Demonstrate recovery without overwriting unrelated progress. |
| 5. Windows release | On disposable test saves, confirm the game lists, loads, saves and reloads both the restored character and an untouched character. Repeat for each supported format and DLC configuration. Package a self-contained Windows x64 build. |

Keep live writes disabled for any format that has not passed the in-game checks. Recheck compatibility after game updates. A valid checksum alone cannot demonstrate that a character will load.

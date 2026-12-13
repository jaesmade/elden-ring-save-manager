# ERSM · Implementation plan

**Current build** — Milestones 1.1 and 1.2 provide verified manual and scheduled backups, retention and export. Milestone 1.3 provides a whole-save preview and a disposable recovery and undo test path. Milestone 2.1 adds the character library and checkpoint comparison. Milestones 2.2 and 2.3 support same-account restore, duplication, slot swaps and character packages on version 260 copies. Milestone 2.4.1 adds direct copying within a save or from another same-account save. Save formats 251 and 260 have been read locally. Neither has been approved for live replacement.

**Remaining Phase 1 release gate** — Validate full recovery and undo in game on disposable same-account saves. Record game build, save version and DLC configuration before enabling any confirmed live replacement.

**Release order** — Ship automatic backups first. Use verified backups to build the character library and recovery tools. Begin advanced editing only after a character can be restored without losing progress in other slots.

| Phase | What players can do | Required demonstration |
| --- | --- | --- |
| 1. Backups and recovery | Keep a history of saves and recover a chosen version. | Recover a byte-identical save after a simulated failure. |
| 2. Character management | Create, copy, delete, archive, import, restore and rearrange characters. | Create a character, copy it to another save, delete and recover the copy while preserving the other nine slots. |
| 3. Advanced editor | Preview and apply supported character changes in stages. | Load, save, reopen and undo each enabled edit on disposable saves. |

Each numbered milestone below is a separate unit of work. Commit working increments and their tests following [AGENTS.md](AGENTS.md). Keep the [README](README.md) aligned with features that have shipped.

## 1. Automatic backups and recovery

### 1.1 Create a verified backup on demand

Add **Back up now** to the dashboard. Use this first milestone to prove the capture and recovery path before adding a timer.

- Use `SteamProfile.Discover` to identify the selected account. Save a full copy of `ER0000.sl2` under `%LOCALAPPDATA%\ERSM\<SteamID>\`. Leave the game's own `.bak` untouched. A local backup on the same drive cannot protect against drive failure.
- Copy into a temporary file with read sharing that allows game writes and replacement. Check size and modification time before and after capture. Run `SaveReader.Read` on the copy with the expected account. Compare its SHA-256 with a fresh read of the source. If the file is busy or changed, retry with bounded delays and preserve the last verified backup.
- Flush and publish verified copies as `snapshots/<sha256>.sl2`. Reuse identical content after verifying it. Store a separate JSON record with schema version, ID, Steam ID, save version, UTC capture time, source timestamp, trigger, hash, byte count and optional label. Publish records only after the snapshot is durable.
- Show a **Backups** view with account, timestamp, reason, roster preview, disk use and verification status. Allow export to a new file outside the game folder. Recheck the hash on export and recovery.

**Acceptance** — Back up an unchanged save twice, restart ERSM and export it. Verify one stored copy, an identical export and an unchanged source. Detect tampering, incomplete records, interrupted copies, locks and insufficient disk space. Never report a failed attempt as a successful backup.

### 1.2 Schedule captures and manage retention

Proposed defaults are adjustable per Steam account.

| Trigger | Behavior |
| --- | --- |
| Enable backups or start ERSM | Capture a baseline for each enabled account if its content has changed. |
| While playing | Check every 5 minutes while ERSM is open. Skip unchanged saves. |
| Game exit | Wait for a stable file and capture the final changed version. Retry if synchronization changes it. |
| Before any ERSM write | Require a verified copy of the exact current file, even when scheduled backups are paused. Cancel the write if protection fails. |

Move process detection out of `MainWindow` into a shared service. Distinguish unknown status from a confirmed exit. Serialize work per account, coalesce overlapping triggers and keep file I/O off the WPF thread. Opening a local file for inspection never enrolls it in automatic backups.

Keep the newest **30 automatic versions per account** by default. Protect manual backups, pinned versions, named checkpoints, outgoing characters and snapshots needed by undo or unfinished operations. Prune only after a successful capture. Delete a snapshot only when no retained record refers to it. Suspend cleanup if the index is unreadable.

Show the latest successful backup, failures, retry action and whether scheduling is active. Closing ERSM stops monitoring. A tray or startup mode can follow later.

**Acceptance** — Use a simulated clock and game process. Verify intervals, game exit, missed events on restart, repeated triggers, account isolation, a save changing mid-copy and retention when several records share one snapshot.

### 1.3 Prove recovery and undo

Implement the [shared write procedure](#shared-write-procedure) against a disposable directory first. **Recover entire save** must list all affected slots and the source date. Keep this action separate from single-character restore. Require explicit confirmation and preserve the file being replaced.

If the live file is damaged, preserve its raw bytes separately and label them unverified. If it is missing, show that no previous file exists. For these cases offer export of a verified recovery copy first. Keep automatic replacement disabled.

**Acceptance** — Simulate interruption before and after replacement, a failed disk write, a changed destination, a second ERSM instance and an interrupted undo. Restart and recover without silently replacing newer data. Pass the in-game checks below before enabling full recovery for a supported configuration.

## 2. Character management

### 2.1 Build the character library

Select a character and choose **Save checkpoint**. Enter a label such as *Before the final boss* and optional notes. A checkpoint references the full verified snapshot plus the source slot, account, name, level, playtime and creation time. Explain that all characters are retained in the underlying snapshot. Labels only affect the library.

Allow searching, filtering by account, comparing versions and extracting one character from a compatible older save. Keep the library independent of the ten active slots. Names can repeat and slots can be reused, so identify a checkpoint by its ID and immutable source.

**Acceptance** — Create two checkpoints from one save, restart and retrieve both from one snapshot. Cover duplicate names, Unicode, deleted slots with stale data and more than ten archived characters.

### 2.2 Restore and duplicate on copies

**Status** — Implemented for new files. Synthetic tests cover slot isolation, outgoing checkpoint recovery and disposable undo. In-game load, save, reopen and undo checks remain pending for each game build and DLC configuration.

Build the candidate from the **current destination save**. Copy the selected character entry and its matching load-screen profile. Update the destination active flag and affected checksums. Preserve all other character entries, unrelated global settings and regulation data. Validate source and destination account, slot version and compatibility before copying. Use the [community character operations](https://elden-ring-save-manager.readthedocs.io/en/stable/user-guide/character-management/) as a reference and verify the layout independently.

Offer an empty slot first. With a full roster, require an explicit destination. Archive the outgoing character before replacement. Show the following comparison before the player confirms.

| | Current slot 03 | Incoming checkpoint |
| --- | --- | --- |
| Character | Mira | Mira |
| Level | 142 | 128 |
| Playtime | 93 h 12 m | 81 h 04 m |
| Library entry | Archive before replacement | Before the final boss |

**Acceptance** — Checkpoint Mira, advance Rowan, restore Mira to slot 03 and recover Mira's outgoing version. Compare the other nine slots and unrelated bytes exactly. Also duplicate into an empty slot, cancel a full-roster replacement and reject an incompatible source. Enable live actions only after the in-game checks pass.

### 2.3 Expand slot operations and portability

**Status** — Slot swaps and single-character packages are implemented for new files. **Save checkpoint** keeps the character on the roster. The proposed **Archive and free slot** action is now part of **Delete character** in milestone 2.4.

- Add **Swap slots** as one operation with a two-slot preview and one undo record. Test both directions and identical names.
- Add a versioned single-character export with the selected entry, matching summary, account, compatibility metadata and content hashes. Exclude unrelated characters. Validate lengths, ownership, checksums and format on import, then use the same destination preview and recovery procedure.

**Acceptance** — Round-trip a character through export and import. Reject truncated packages and account mismatches. Verify that swapping twice restores the original and an archived character can return to an existing free slot.

### 2.4 Delete, copy and create characters

**Status** — In progress. Direct copying (2.4.1) is implemented for version 260 Windows Steam saves with new-file export and synthetic verification. In-game checks are pending. Deletion and creation remain unavailable until their respective in-game comparisons and validation pass. Keep live replacement disabled.

Use the selected Steam roster as the destination. Offer **Copy character** and **Delete character** on occupied rows, **Create character** and **Copy here** on empty rows. Keep drag-and-drop for swaps. Preview the affected slots and the roster before and after the change. Identify each selection by file path, save hash and slot number so duplicate names stay distinct.

#### 2.4.1 Copy within a save or from another save

- Choose **This save** or **Other save**. For another save, open a read-only `.sl2` or `.bak` and show its account, timestamp and roster. Select an occupied source directly, without requiring a manual checkpoint or package export.
- Suggest the first empty destination. Block copying a slot onto itself in the same save. Allow matching slot numbers across different saves. For an occupied target, require explicit replacement confirmation and verify an outgoing checkpoint first. A full roster must never trigger automatic replacement.
- Reuse the 2.2 transfer path. Verify both saves, matching Steam ownership and format, then recheck both hashes before export. Copy the complete character and profile into the destination baseline. Preserve the source character and all unrelated destination data.

**Acceptance** — Duplicate slot 03 into slot 07 in the same save, then copy slot 03 from another save into slot 03 and recover the displaced character. Test empty sources, duplicate names, full rosters, cancellation, changed files, corrupt saves and incompatible accounts or versions.

#### 2.4.2 Delete a character and recover it

**Status** — In progress. [Deletion preview and recovery preparation](README.md#preview-deletion-and-prepare-recovery) and the [read-only comparison tool](README.md#compare-a-disposable-in-game-deletion) are implemented. Synthetic checks cover protecting a selected character and restoring it after simulated slot reuse. No paired in-game saves have been evaluated yet. Keep deletion disabled.

- Show the exact slot, name, level and playtime being removed. Explain that the exported roster will have a free slot and the character will remain recoverable in the library. Require explicit confirmation, a verified full backup and a protected **Before deletion** checkpoint. Leave existing checkpoints and backups intact.
- Compare disposable saves before and after an in-game deletion to establish how the entry, load-screen profile, active flag and checksums change. Verify which bytes may remain inactive. Keep deletion unavailable until the empty slot can be loaded, reused and restored safely. Swapping an existing empty slot does not prove deletion works.

**Acceptance** — Delete one of two identically named characters, reopen the copy, reuse the free slot and restore the deleted character from its checkpoint into another free slot. Verify the last-character case separately. Reject empty slots, stale previews and failed protection without publishing a file.

#### 2.4.3 Create a new character inside ERSM

- Open a creator on an empty slot. Enter a **name**, select a **starting class** and customize **appearance**. Offer body type, face presets and features, skin tone, hair style and color, and eye color. Allow resetting appearance and reviewing all choices before export. Show class starting values and clearly list defaults for other starting choices. If all ten slots are occupied, explain how to free one first.
- Establish a fresh starting state from controlled, disposable in-game creations. Compare saves that differ by one choice at a time. Implement the minimum versioned reader and writer in `Ersm.Core` needed to initialize a new character. Verify unchanged data round-trips byte for byte before generating entries. Players should not need to supply a starter character.
- Validate encoded name length and Unicode, class defaults, appearance ranges and combinations. Initialize fresh progress, identity and account data, synchronize the character entry and load-screen profile, set occupancy and recompute required integrity values. Block unsupported choices and incomplete initial states. Never carry over another character's progress.

**Acceptance** — Create a character from an empty slot entirely in ERSM. Test every offered class, distinct appearances, Unicode names, boundary values, invalid inputs, cancellation and a full roster. Compare against equivalent in-game starters. Verify the name, class, appearance and fresh progress in game, then save, quit and reload.

**Milestone exit** — Use the [shared write procedure](#shared-write-procedure) for protection and staging. Reopen each export, verify checksums and compare the other nine slots and unrelated bytes exactly. Confirm both input files remain unchanged. Test interrupted writes and recovery. On disposable saves, create a character, copy it into another save, delete the copy and restore it while retaining newer progress in an unrelated slot. Record the [release checks](#release-checks) separately for each operation.

## 3. Advanced character editor

Start after Phase 2 passes its recovery and isolation checks. Keep the editor opt-in and intended for offline use with disposable copies during validation. ERSM cannot guarantee online compatibility. Exclude account reassignment, live game memory changes and modded formats from this plan.

### 3.1 Decode and preview without saving

Extend the version-aware reader and writer from 2.4.3 to existing characters with varying progress. Follow the [PC save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/) for variable-length sections, character data, duplicated fields and integrity values. Preserve unknown bytes. A decode and re-encode with no edits must produce an identical file.

Show **Original**, **Proposed** and any dependent changes. Validate in memory. Allow **Reset**, **Cancel** and **Export edited copy** before offering live apply. Disable unsupported fields with a reason.

### 3.2 Enable one group of edits at a time

| Order | Feature | Validation before enabling it |
| --- | --- | --- |
| 1 | Character name | Respect the encoded name limit, preserve Unicode and match the character data to the load-screen summary. |
| 2 | Held runes | Validate the field range. Distinguish spendable runes from cumulative rune history. |
| 3 | Attributes and level | Validate class minimums, bounds, level allocation and dependent values. Preview all resulting changes together. |
| 4 | Inventory | Start with quantities of existing supported items. Check stack limits, storage, item identity and version-specific item data. Defer adding or removing entries until references round-trip correctly. |
| 5 | Equipment | Start with owned, compatible items. Check slot restrictions, inventory references and the load-screen equipment summary. |

For each group, synchronize affected profile fields, internal player data hashes and entry checksums. Compare the result with an explicit list of permitted byte ranges for that operation. Block edits if any required field or dependency is unknown.

**Acceptance** — Test valid changes, boundary values, invalid combinations, cancellation, stale previews and undo for every group. Verify the edited and untouched characters in game. A passing name edit does not enable equipment edits.

## Shared write procedure

All recovery, character management and editor actions use one implementation in `Ersm.Core`. The desktop layer handles selection, previews, confirmations and status. No UI event handler writes directly to a game file.

1. **Select and validate.** Require an explicitly selected Windows Steam destination, a compatible same-account source and a tested operation. Files opened through **Open save** remain inspection or import sources. Require the game to be closed and ask the player to wait for Steam Cloud to finish. If game status is unknown, block writes. See [Steam's conflict guidance](https://help.steampowered.com/en/faqs/view/68D2-35AB-09A9-7678).
2. **Preview and protect.** Bind the preview to the destination path, account and SHA-256. After confirmation, acquire a per-account lock across ERSM instances. Reject a stale preview. Create and verify a pre-change backup and any required outgoing checkpoints.
3. **Stage and verify.** Write a temporary file beside the destination. Flush, reopen, validate the roster and checksums, then check permitted byte changes. For whole-save recovery require exact equality with the selected snapshot.
4. **Replace and record.** Persist a pending operation with the source, recovery reference and before/after hashes. Recheck the game state and live hash immediately before file replacement. Retain the displaced file and verify both it and the installed result. If anything differs unexpectedly, preserve all versions and show recovery options.
5. **Restart and undo.** Compare pending hashes on startup. Distinguish an unapplied change, a completed change and an unexpected file. Never overwrite an unexpected file automatically. Offer direct undo only if the current hash matches the recorded result. After further play, offer to restore the outgoing character individually or review a separate full recovery.

## Release checks

- Run `dotnet build ERSM.slnx -c Release` and `dotnet test ERSM.slnx -c Release --no-build`. Extend the existing synthetic fixtures and add tests for storage, scheduling, recovery, slot operations and each editor group as they ship.
- Keep personal saves and backups out of Git. Use disposable same-account saves for in-game tests. Compare roster details with **Load Game**, load the changed character and an untouched one, save, quit, reopen and verify both. Confirm undo or checkpoint recovery after another session.
- Record results per game build, save version, DLC configuration and operation. Keep unknown combinations read-only and recheck compatibility after updates. Valid checksums alone do not establish that the game can load the result.
- Publish the tested Windows x64 build with the supported operations and limitations documented. Verify storage and recovery across application upgrades.

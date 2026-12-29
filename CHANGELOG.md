# ERSM · Change history

This is the record of completed changes to ERSM. See the [usage guide](README.md) for current controls and the [implementation plan](PLAN.md) for upcoming work.

## v0.4.0-beta.1 — The World Update

- Character creation now offers an optional full map reveal and fog removal for exported saves.

- Removed the Swap slots sidebar button. Drag slots or press Ctrl+Shift+S to move or swap characters.

### Map fragments and fog of war

- Added export-only fragment reveals and independent fog clearing with region search, bulk selection and draft review. Surface and underground share fog. In-game verification remains open.

### 2026-12-29 · Publish ERSM as one Windows executable

- Release publishing now bundles the .NET runtime, WPF and editor in a compressed x64 executable. Debug symbols stay in the build directories.

### 2026-12-29 · Remember display settings

- Light theme, compact tables and playtime seconds now persist per Windows account. Missing or unreadable settings fall back to the defaults.

### 2026-12-29 · Gilded character workspace

- Added File, Settings and Help menus, a simpler character roster and session display options for compact tables, light mode and playtime seconds.
- Moved character tools into a sidebar with a combined draft review. Narrow windows use a Tools menu. Returning to the roster asks before discarding changes.
- Added Steam destination confirmation for existing character edits. Grace changes and local saves remain export-only.

### 2026-12-29 · Export Sites of Grace unlocks

- Added searchable destinations with region and status filters, bulk selection and a separate list of pending unlocks.
- Added missing play regions and preserved existing unlocks. Known boss prerequisites and the expansion marker limit selection. Both Leyndell phases remain read-only.
- Added generated-save and desktop checks. Grace edits require an export while in-game verification is pending.

### 2026-12-28 · Add and upgrade Spirit Ashes

- Added 84 searchable summons with independent +0 to +10 levels in carried inventory and storage. Upgrades preserve verified quick-item and pouch assignments.
- Added an undoable batch for the six legendary ashes. The batch skips owned copies in either location. Spell and Spirit Ash acquisitions now update their shared collection record together.
- Added generated-save and desktop tests. In-game validation and Steam achievement behavior remain pending.

### 2026-12-28 · Add and edit spells

- Added 84 sorceries and 129 incantations, including all seven legendary spells. Add individual copies or collect the missing legendary spells in one undoable action.
- Added spell removal, memorization, reordering and active spell selection. Memory checks include multi-slot costs, Memory Stones and Moon of Nokstella.
- Tested generated saves and the desktop workflow. In-game reloads and Steam achievement behavior remain unverified.

### 2026-12-28 · Add and edit talismans

- Added 115 base-game talismans and 39 expansion talismans. Add a carried copy, replace a single carried or stored copy, equip, swap or unequip in unlocked slots.
- Added all eight legendary talismans with a separate progress count and an undoable **Add missing** action. Existing copies in storage count toward ownership.
- Added checks for conflicting variants, occupied extra spell slots, duplicates and resource bars. Tested combined exports and the desktop controls using generated characters. In-game results and Steam achievement behavior remain unverified.

### 2026-12-28 · Add legendary armaments

- Added all nine legendary armaments to the gear picker, bringing the full weapon and shield catalogue to 487. Add one copy or complete the set in one undoable action. The batch skips owned and pending copies, including upgraded and stored weapons.
- Added a preview of the character’s recorded legendary armament count. Only newly added armaments update acquisition progress. Generated characters cover individual records, batch additions and export checks. In-game behavior and Steam achievement unlocks are unverified.

### 2026-12-28 · Add gear and customize weapon skills

- Added a searchable gear picker with up to 478 weapons and shields and 720 pieces of armor. New copies can be upgraded, customized and equipped in the same draft.
- Added 116 Ashes of War, compatible affinity choices, restoration of the original skill and undo. Replaced Ashes return to carried inventory. Expansion options depend on the save’s content flags.
- Checked gear allocation, duplicate copies, combined inventory edits, attachment changes and full inventories with generated characters. This initial picker excluded legendary armaments. In-game verification is pending.

### 2026-12-28 · Edit owned equipment

- Added a searchable equipment editor for hand slots, armor, arrows, bolts and equipped talisman order. Duplicate weapons retain independent upgrade levels and inventory links.
- Added standard and Somber weapon upgrades and 81 armor variant pairs. The draft shows changes to the highest weapon level, preserves attached Ashes of War and checks equipment against the load-screen profile.
- Tested all twelve generated starting loadouts and combined exports with inventory and character edits. In-game confirmation is pending.

### 2026-12-27 · Edit inventory and storage

- Added search, quantity editing, additions and removal for 201 base-game goods in carried inventory and storage. Review all changes before applying them to the character draft.
- Protected linked items, checked stack and capacity limits, and preserved acquisition history and existing auto-refill preferences. Inventory edits can be exported or applied alongside character edits.
- Tested with generated characters and the desktop inventory dialog. In-game confirmation is pending.

### 2026-12-27 · Edit attributes and level

- Added eight attribute inputs, class minimums, individual resets, a target level and optional even distribution. The review shows level, HP, FP, stamina and rune totals alongside name changes.
- Synchronized the player level, load-screen level and dependent checksums. A higher level can raise the minimum lifetime rune total while leaving the held balance untouched.
- Verified allocation for all twelve classes with generated characters. Checked byte preservation, combined edits, reset, invalid inputs and the desktop layout. In-game confirmation is pending.

### 2026-12-25 · Edit held runes alongside the character name

- Added **Set balance** and **Add runes** with independent name and amount resets. The review shows held runes and lifetime earnings for the original and proposed character.
- Verified the lifetime profile copy and both player checksums across 159 occupied slots. Combined name and rune exports reopened successfully for 16 sample slots. The original files stayed unchanged.
- Added a read-only comparison for measured gains and purchases. Controlled purchase and in-game reload checks are pending.

### 2026-12-25 · Start Phase 3 with character renaming

- Added **Edit…** to occupied v260 slots with a side-by-side name review, length validation, reset, export and explicit Steam saving.
- Reused the variable-length slot reader to verify names, levels and owners, including v260 characters with a recognized older version history. Renames can change only the character and profile names and their entry checksums. In-game confirmation is pending.
- Moved in-game slider mapping, additional appearance presets and class combinations to low priority.

### 2026-12-24 · Prepare custom appearance sliders

- Added a read-only `--looks` comparison for four fresh characters in one save. It tests a predicted value against the fourth face and checks for linked changes.
- Added sliders, exact input, reset controls and a draft review for native creation. The first control stays hidden pending an in-game capture.
- Tested custom exports on synthetic saves. ERSM checks the reviewed slot, load-screen face and appearance trailer. Custom drafts remain export-only while preset creation retains its existing Steam support.

### 2026-12-24 · Add the remaining five base classes and both knights

- Enabled Hero, Astrologer, Prophet, Prisoner, Confessor, Idus Knight and Heavy Knight with the captured Type A, Young, Warrior appearance and no keepsake. The editor now offers 38 combinations across 12 classes.
- Added starting spells to the preview, copied build, inventory, memorized slots, acquisition history and player checksums. The keepsake report filters these spells. Both observed Hero inventory orders remain supported.
- Verified the seven original starts and reopened seven temporary native exports. In-game confirmation of these generated starts is pending.

### 2026-12-24 · Generate all nine Vagabond keepsakes

- Added the nine tested choices for Type A, Young Vagabonds with the Warrior preset. The 31 supported combinations include the existing no-keepsake starts.
- Reproduced equipped talismans, bonus HP, quick items, key-item stacks, active history, player checksums and Cracked Pot flags. The [keepsake report](README.md#compare-keepsakes) now includes the separate key-item list.
- Verified the ten in-game samples and reopened ten test exports. In-game confirmation of the new generated starts is pending.

### 2026-12-24 · Identify Golden Seed and inspect keepsake samples

- The Warrior's recorded keepsake now appears as Golden Seed. Its label, inventory entry, quantity and item history share a single definition. The 22 supported starts are unchanged.
- Added a read-only `--keepsakes` report for comparing multiple fresh slots in one file. Unrecognized codes remain unavailable for generation.

### 2026-12-24 · Restore mouse input on dropdowns

- Fixed the dark theme shrinking the clickable area to zero. Clicking the text or arrow opens the list again.
- Added a Windows regression check for opening and selecting options in all five creation fields and both slot pickers.

### 2026-12-24 · Improve dropdown contrast and show playtime seconds

- Creation and slot dropdowns now use light text on dark backgrounds, with gold highlighting for mouse and keyboard selection.
- The roster, slot lists and edit reviews show hours, minutes and seconds. The playtime column fits the longest time, and narrow slot summaries keep the full time together. Saved values are unchanged.

### 2026-12-24 · Save native characters to Steam

- After the player confirmed native creation in game, enabled **Create in Steam slot** for native starts on a selected Steam profile. Files opened manually still require a separate export.
- Verified on a temporary profile that the installed save matches the reviewed export, preserves the game backup and refuses a write if the game starts or the destination changes during staging.

### 2026-12-24 · Open Create in native mode

- The desktop form now offers native generation immediately without scanning a sample folder. The review shows the new character at zero playtime and offers a separate export. Select **Use sample folder…** for the existing capture-based workflow.
- Offscreen checks covered all 22 native combinations, local and Steam review controls, missing samples, and switching between modes.

### 2026-12-24 · Generate native v260 character slots

- Built all 22 supported starts without a donor, including class-specific world parameters, map defaults, inactive history, DLC flags and player checksums. Native previews keep a stable random header and start at zero playtime. The writer allows native exports only.
- All 22 disposable exports reopened and preserved unrelated data. Five reference tests compare entire slot bodies and profiles with in-game captures after standardizing names, account, playtime, random words and unused bytes. The Release build and 156 tests passed. Other DLC configurations and in-game loading remain unverified.

### 2026-12-24 · Create characters from verified fresh saves

- Empty v260 slots now support a named character from a matching same-account start. The form filters all choices to verified combinations in the selected folder. Review the roster before exporting a new save or explicitly creating the character in a selected Steam profile.
- ERSM preserves the source slot's world, playtime and unknown fields. It verifies both name fields, the selected slot index, checksums, starting data and preservation of unrelated bytes. Independent generation of a complete slot remains unfinished.
- All 22 supported combinations exported and reopened with Unicode names on disposable copies. The Release build, 147 tests, simulated Steam write and offscreen selection checks passed. In-game loading, saving and reloading remain unverified.

### 2026-12-24 · Generate default Aristocrat appearances

- Added both body types at all three ages to the desktop preview and verifier. Type B Warrior and Aristocrat share model IDs 10–12. Named checks require the selected preset, while numeric checks compare the full generated appearance against the slot and profile.
- All six Aristocrat defaults matched both copies. The Release build, 142 tests and offscreen color preview checks passed. All 32 fresh starts passed the inventory and world checks, including 30 with independently generated appearances. Character creation remains preview-only.

### 2026-12-24 · Verify later Vagabond inventory allocations

- Reconstructed the reordered second cycle, alternate third-cycle inventory order and two fourth-cycle layouts, including four shared weapons allocated in the preceding cycle. Added two observed event patterns and recognized option code 2 for Type A Vagabonds without a keepsake.
- The Release build and 136 tests passed. All 32 fresh characters matched the inventory and world checks. The meaning of option code 2 remains unconfirmed.

### 2026-12-24 · Generate every default Truth-Seeker appearance

- Added Mature and Aged for Type A and all three ages for Type B. Both body types use models 140–142. The desktop preview and verifier choose the face settings, body proportions and colors by body type.
- All six combinations matched both the character slot and load-screen profile. All 26 fresh starts passed the world and inventory comparisons, including 24 with independently generated appearances. The Release build, 128 tests and offscreen preview checks passed. Creating a playable slot remains unavailable.

### 2026-12-24 · Verify additional Vagabond starts

- The new Truth-Seeker samples showed three more starting event patterns and a third inventory allocation cycle. ERSM now checks 16 observed flag combinations and reconstructs the third cycle for Vagabonds, including equipment and attachment references.
- All 26 fresh starts passed the inventory and world comparisons. The Release build and 123 tests passed.

### 2026-12-24 · Move upgraded characters with v210 history

- Fixed a Steam account verification error when moving or swapping a migrated character that the game had saved as v260 with its v210 base history intact. ERSM checks the slot layout, owner, name and level before exchanging the complete entries.
- An occupied-slot swap and an empty-slot move on disposable samples both reversed byte for byte. The Release build and 117 tests passed. In-game verification is still pending.

### 2026-12-24 · Recognize two additional starting event patterns

- Five fresh Vagabonds in a single capture revealed two more combinations of event flags. The verifier now recognizes 13 complete patterns and still rejects incomplete pairs and unseen combinations.
- All 21 fresh starts passed the inventory and world checks, including 19 with matching default appearances. The Release build and 114 tests passed.

### 2026-12-24 · Verify a single character addition

- Added a read-only `--roster` comparison. It checks the new character's starting profile, the observed slot index, and preservation of every other entry, occupancy flag and profile. It counts changed global bytes after the profile table separately.
- Nine isolated additions passed, including the new character in slot 10. Four earlier comparisons correctly reported a second change in slot 01. The Release build and 110 tests passed.

### 2026-12-24 · Generate the Young Type A Truth-Seeker preset

- Added Truth-Seeker model 140, face and body settings, and color swatches. The desktop draft and read-only verifier share the same preset definitions. The verifier accepts a preset and age, an age alone for Warrior, or a numeric model.
- The new appearance matched both slot 10 and its load-screen profile. All 16 fresh characters passed the world and inventory checks, including 14 with independently generated appearances. The Release build, 109 tests and an offscreen desktop check passed. Other Truth-Seeker combinations remain text-only.

### 2026-12-24 · Verify an alternate Vagabond inventory order

- A fresh slot 10 character had the same Vagabond gear with all twelve inventory order values shifted by 128 and two different counters. The generator reconstructs this layout independently of the appearance preset.
- All 16 fresh characters passed the inventory, history and world checks. The Release build and 107 tests passed, including rejection of inconsistent order values and counters.

### 2026-12-24 · Check complete starting event patterns

- The Type B captures show that a single event choice cannot predict the other variable flags. The world generator now supports 11 observed combinations across eight choices. It rejects incomplete flag pairs, multiple choices and unseen combinations.
- All 15 fresh characters passed the combined world and inventory checks. The 13 with default Warrior appearances also passed independent face generation. The Release build and 106 tests passed. No save writes changed.

### 2026-12-24 · Rebuild two additional Vagabond inventories

- Added the second allocation cycle seen on two fresh Vagabonds. One layout skips four indices after the first three shared weapons. The verifier reconstructs the complete table and checks the equipment and inventory references against it.
- All 15 fresh characters passed the inventory and history checks. The Release build and 102 tests passed, including rejection of changed attachment and equipment references.

### 2026-12-24 · Generate Type B Warrior appearance by age

- Added the default Type B face, hair, cosmetics and colors to the desktop draft and comparison tool. The requested Young, Mature and Aged sequence matched models 10, 11 and 12 in slots 02, 05 and 06 of one save. The earlier body sample also matched Young.
- All three generated appearances matched both the slot and load-screen profile. The Release build, 100 tests and an offscreen check of the desktop colors passed. Numeric models for the wrong body and mismatched ages were rejected. Character creation remains preview-only.

### 2026-12-23 · Generate starting Sites of Grace and offline lists

- The experimental `--world` comparison now checks the full 128 KiB offline block between the spawn data and weather. It accepts any ordering of the seven starting Sites of Grace. It rejects duplicate or unknown IDs, activation, messages and other changes to the observed offline defaults.
- All twelve fresh characters passed the extended world check. The Release build and 96 tests passed, including a reordered list, malformed records and checks that `--history` remains independent of the world state.

### 2026-12-23 · Generate Type A Warrior appearance by age

- Three controlled captures confirmed Young (0), Mature (1) and Aged (2). The face model is the only change within both appearance copies. The earlier age sample matched Aged.
- The desktop draft now previews skin, hair and eye colors from the generated appearance. Other combinations still support text drafts. The comparison tool accepts the three age names and numeric models.
- All nine matching appearances passed alongside their world checks. The Release build, 95 tests and an offscreen desktop check passed. The tool rejected mismatched ages. No saves were written.

### 2026-12-23 · Recognize two more starting world patterns

- The three age captures revealed two additional event choices and two flags that were clear together. The read-only world check accepts both observed patterns and rejects either flag changing independently. The cause of this variation is unknown.
- All twelve fresh characters passed the world comparison. The Release build and 91 tests passed, including checks for unobserved flag combinations. Save writes are unchanged.

### 2026-12-23 · Generate and check v260 starting world data

- Added an experimental read-only world check for the starting map, tutorial data, event flags, five area blocks, position and environment. It accepts the six observed event variants and validates variable inputs from the capture. Network data and global settings are excluded.
- All nine fresh characters passed the world check. Six also passed combined appearance generation. The Release build and 86 tests passed, including rejection of changed flags, invalid positions, damaged area blocks and invalid times. CLI checks covered older modes, malformed options and an empty slot.
- Coverage is limited to fresh starts from one DLC-enabled installation. No player saves were written and the desktop creation flow remains preview-only.

### 2026-12-23 · Generate default v260 appearance

- Added age to the desktop draft and copied summary. The read-only appearance verifier independently builds two observed face models for body code 1, including the slot overrides and load-screen appearance. Age labels remain separate from model IDs.
- Six fresh characters matched. The other three used different settings and failed the default comparison as expected. The Release build, 77 tests and an offscreen desktop selection check passed. No save writes changed.

### 2026-12-23 · Verify starting gestures, region and item history

- The read-only `--history` check includes inventory verification and reconstructs the starting gesture list, initial region and active item history. It excludes inactive history records and event flags.
- All nine occupied samples matched. The Release build and 75 tests passed. CLI checks covered the empty baseline, invalid options, ordinary verification and both comparison modes. No changes to playable saves.

### 2026-12-23 · Rebuild v260 starting inventories

- Added an optional read-only inventory check. ERSM reconstructs the item table, equipped references, quantities, projectile list and empty storage from the observed class and keepsake defaults and the first item index.
- All nine fresh characters matched byte for byte in the checked regions, including the replacement Wretch in slot 02. Its name and slot 01 also differed, so it cannot isolate global changes. The baseline was rejected as empty.
- Release build and 73 tests passed, including wraparound, ammunition quantities and mismatched references. Creation remains preview-only. No change to existing save writes.

### 2026-12-23 · Verify fresh v260 character data

- Added a read-only check for a partial character initializer. It reproduced the 432-byte player block, 88-byte equipment ID list and 588-byte load-screen profile in eight fresh slot 02 captures across seven class IDs. The player reported game version 1.17 with DLC enabled.
- Appearance bytes and option codes come from each capture. Several samples changed class alongside another choice, so the individual option mappings remain unconfirmed. No save writes or compatibility changes.
- The Release build and 63 synthetic tests passed. The verifier rejected both empty-slot inputs as expected. The intended repeat was identical to the baseline.

### 2026-12-14 · Fresh character comparison tool

- Compare an empty v260 slot with a newly occupied slot or compare two occupied variants. The read-only tool lists changed ranges and flags changes elsewhere in the save.
- Release build and all 54 tests passed, including synthetic creation, variant and invalid-input checks. No in-game creation samples were available to verify field mappings.

### 2026-12-14 · Create character preview

- Choose an empty v260 slot, draft a character with one of ten base classes and copy the build as text. Drafts never write save data and close without persistence.
- Release build and 51 tests passed. An offscreen desktop check covered class selection and copy eligibility for empty, valid and oversized names. No playable slot is generated yet.

### 2026-12-14 · Character deletion confirmed in game

- The player confirmed that character deletion works in game. Deleting the last character and reusing a freed slot still need separate confirmation. This update changes documentation only.

### 2026-12-14 · Faster roster editing

- Open migration from either listed save with the sidebar button or **Ctrl+M**. The sidebar shows versions and slot usage. Copy and migration now have clickable source and destination rosters side by side with the first free destination suggested.
- The Release build and all 48 tests passed. Offscreen desktop checks covered both directions into the migration screen, unavailable characters, switching sources and the compact layout.
- Save directly from the preview. Replacement and deletion buttons identify the affected Steam slot. The only remaining checkbox confirms a Steam ID change. Successful edits return to the roster automatically and show the result in the footer.
- The player confirmed v251 to v260 migration in game. Save compatibility, game checks and stale-file protection are unchanged. Steam edits still have no undo or automatic backup. Local files remain export-only.
- Offscreen checks on temporary profiles covered a direct deletion, automatic close, stale writes, replacement labels, invalid selections and ownership consent resets.

### 2026-12-14 · Experimental v251 to v260 character migration

- Select the v260 destination and choose **Copy here**. **Use v251 save** selects a single detected older source. **Other save** lets you browse for one. Review both Steam IDs and confirm ownership before transferring between your accounts. Changing either slot or the source resets consent.
- The Release build and all 48 tests passed. Offscreen desktop checks on synthetic saves covered account confirmation, replacement, stale selections, export and ordinary roster edits. The player reported that basic copy and deletion worked in game. Migration still needs an in-game check.
- Ersm.Core can copy a v251 character from a v251 PC save into a v260 save. It validates each occupied source slot separately and preserves the character's version history for the game to upgrade. Older slots such as v210 and downgrades are unsupported.
- Transferring between the player's own Steam accounts requires separate confirmation. The editor locates and checks the embedded owner through the v251 layout, changes only that field in the character data and updates checksums. Regular v260 copies and character packages still require matching accounts.
- Read-only previews accepted eight v251 slots and rejected a v210 slot in a mixed save. Synthetic tests cover whole-file comparisons, malformed fields, stale sources, replacement consent, in-place edits and slot reuse. In-game loading and DLC compatibility are unverified. Keep your own backup before applying an edit.

### 2026-12-14 · Experimental Steam save editing

- Choose **Apply to Steam save** from a roster preview to edit the selected Steam account in place. A separate confirmation names the edit, account and file. Closing the dialog refreshes the roster. **Export new save** remains available and is the only option for files opened from disk.
- The Release build and all 44 synthetic tests passed. Offscreen WPF checks covered confirmation resets, local export restrictions and identical deletion results from export and in-place editing on a temporary profile. No player save was edited in testing.
- Added explicit in-place operations to Ersm.Core for copy, move, swap, character import and deletion on a selected version 260 Steam profile. The editor stages each change, rechecks the game and save, replaces `ER0000.sl2` and verifies both the installed and displaced files. A successful edit leaves no undo copy. Existing `.bak` files stay untouched.
- Experimental deletion clears the selected occupancy flag and updates the global checksum. The inactive entry and load-screen profile stay intact. In-game loading, slot reuse and DLC compatibility are unverified.
- Four focused tests passed on temporary synthetic profiles, including a full roster, last-character deletion, slot reuse, byte-identical restoration from a package, a stale save and interrupted staging.

### 2026-12-14 · Edit saves directly from the roster

- Removed manual and scheduled backups, retention, checkpoints, the character library, recovery and undo. Existing files and settings remain on disk. The editor no longer reads that history or prunes it.
- Copy, move, swap and import characters from Steam or local version 260 saves. Export version 1 character packages directly from occupied slots. Edits use new files only. Replacing a character in a copy or import requires separate confirmation.
- The Release build and 40 synthetic tests passed, including unchanged input files, stale selections, failed writes and package round trips. Offscreen WPF checks covered Steam and local rosters, copy, import, swap and deletion preview. Deletion remains preview-only. In-game and DLC checks are pending.

### 2026-12-14 · Refocus the roadmap on save editing

- Replaced the backup-first release plan with roster operations, character creation and deletion, runes, stats, inventory, equipment, Sites of Grace, maps and fog of war.
- Checked the roadmap against the existing roster controls and the deletion comparison tool. This documentation change leaves app behavior and existing files unchanged.

### 2026-12-14 · 2.4.2 Deletion and recovery preparation

- Added **Deletion preview** for occupied version 260 Steam slots. Review the proposed roster and last-character warning. Explicit confirmation creates a verified full backup and a protected **Before deletion** checkpoint. Both survive automatic cleanup. The preview cannot remove a character or export a changed file.
- The Release build and 69 synthetic tests passed. Tests restored the selected character from two identically named entries after simulated slot reuse while preserving another character's newer progress. Offscreen WPF checks covered cancellation, protection, stale inputs and the last-character warning. Recovery records can remain after failed attempts.
- Added a [read-only comparison tool](README.md#compare-a-disposable-in-game-deletion) for disposable before and after saves. It distinguishes changes to the selected entry, profile, occupancy and checksums from changes elsewhere in the file.
- The Release build and three focused synthetic tests passed. Command-line checks distinguished an isolated change, an unrelated byte change and a wrong slot. No in-game deletion pairs have been tested. Deletion remains unavailable and backup retention is unchanged.

### 2026-12-14 · Preserve the save filename on export

- Full-save exports now suggest the selected Steam save's filename, usually `ER0000.sl2`, including when copying from another file. Character packages retain their `.ersmchar` names. Existing files remain protected and backup retention is unchanged.
- The Release build and all 62 tests passed. An offscreen desktop check copied from a differently named backup, exported under the original filename in a separate folder and confirmed that a second export could not overwrite it.

### 2026-12-14 · 2.4.1 Direct character copies

- Added **Copy character** and **Copy here** to the Steam dashboard. Choose **This save** or open another `.sl2` or `.bak` read-only. Review all ten slots side by side and confirm any replacement separately. A full roster starts with no destination selected.
- Offscreen WPF checks on synthetic saves covered row actions, source changes, confirmation resets, full rosters and a cross-save export with a verified outgoing checkpoint. Drag scrolling now accounts for taller rows on narrow windows. Swap, checkpoint and package regression checks passed.
- Added same-save and cross-save copy previews and exports in Ersm.Core. Both inputs must be version 260 saves from the same Steam account. ERSM rechecks both hashes before publishing a new file. Live saves and backup retention stay unchanged.
- Copying needs no incoming checkpoint. An occupied destination requires explicit replacement confirmation and a verified outgoing checkpoint. The full backup and any outgoing checkpoint can remain after an interrupted export.
- The Release build and 61 synthetic tests passed. New checks cover slot 03 to 07, same-number copies between saves, duplicate names, full rosters, cancellation, stale and incompatible inputs, interrupted staging, byte isolation and exact recovery of the displaced character. In-game and DLC compatibility remain unverified.

### 2026-12-14 · Milestone 2.4 roadmap

- Documented the scope and acceptance checks for character management in [milestone 2.4](PLAN.md#24-delete-copy-and-create-characters). Consolidated the earlier slot removal proposal under deletion and clarified which character parsing work precedes Phase 3.
- Checked the roadmap sequence and internal links. This documentation update leaves the app, save compatibility, backups and recovery unchanged.

### 2026-12-14 · Drag-and-drop slot swaps

- Drag a character onto another occupied or empty slot on a version 260 Steam roster. The dashboard highlights the destination, scrolls at the edges and opens the swap preview with both slots selected. **Esc** cancels the drag. **Swap slots** remains available for keyboard users.
- Dropping only selects the pair. Export still requires confirmation, protects the original with a full backup and writes a new copy. Save compatibility, retention and recovery are unchanged.
- Offscreen WPF checks with synthetic saves covered duplicate names, empty destinations, source and target highlights, cancelled drags, scrolling to both ends and the unconfirmed preview. In-game behavior remains unverified.

### 2026-12-14 · 2.3 Slot swaps and character portability

- Added **Export character** and **Import character** in the library. A version 1 `.ersmchar` package holds one version 260 character, its profile and its original Steam ID. Imports use the existing same-account destination preview, full backup and outgoing checkpoint procedure. Only a new save copy is produced.
- The Release build passed all 55 synthetic tests, including a package round trip into a free slot without the original history. Tests reject truncation, trailing data, malformed headers, damaged checksums, mismatched accounts and changed packages. Offscreen WPF checks covered import preview and confirmation. A separate export check produced byte-identical results for package import and direct checkpoint restore.
- Added **Swap slots** with a two-slot preview and one protected backup. Version 260 copies exchange complete entries, load-screen profiles and active flags. Swaps preserve existing inactive data and leave the original unchanged.
- Synthetic checks cover duplicate names, reversing a swap byte for byte, undoing both slots together on disposable files, invalid pairs, stale previews and new-file export. Offscreen WPF checks covered both sides of the preview and resetting confirmation.
- **Archive and free slot** remains disabled pending in-game validation of the empty-slot representation. Saving a checkpoint still leaves the roster intact.

### 2026-12-13 · 2.2 Restore and duplicate on copies

- Added **Restore or duplicate** in the character library. Choose a Steam profile, compare a slot with a checkpoint and confirm **Export new save**. ERSM suggests an empty slot and requires an explicit choice for a full roster. Existing files cannot be overwritten.
- Added same-account character transfers in Ersm.Core. ERSM starts with a verified copy of the current save, copies one full character and profile, updates occupancy and checksums, then checks every unrelated byte.
- The shared recovery procedure protects the current save and archives an occupied destination before publishing the copy. Both records survive automatic cleanup. A failed attempt can leave these protective records behind.
- Only version 260 copies with compatible slot versions and matching Steam account markers are supported. Read-only local inspection found mixed slot versions in a version 251 file. The account marker check does not establish in-game or DLC compatibility. Live replacement remains disabled.
- The Release build passed 48 synthetic tests. Tests restored an older Mira while preserving Rowan's newer progress, recovered the outgoing Mira after further play, duplicated into an inactive slot and verified byte-identical undo after an interruption. Tests also covered full-roster cancellation, stale previews, missing protection and incompatible inputs.
- Offscreen WPF checks covered account selection, the comparison, empty and full rosters, and clearing confirmation on a slot change. A separate synthetic export passed the desktop game-status check and left the original file unchanged.

### 2026-12-13 · 2.1 Character library

- Added **Save checkpoint** to occupied slots and verified backups. **Open save** can provide an older version without enabling automatic backups for that file. The library supports account filters, search and side-by-side comparison.
- Added checkpoint storage and search in Ersm.Core. Each checkpoint keeps a verified full snapshot, one occupied slot, its load-screen details, a label and optional notes. Identical snapshots share disk space.
- Checkpoints survive automatic cleanup and leave the latest scheduled backup unchanged. Existing backup records remain readable. Older builds may report checkpoint records as unreadable and suspend cleanup.
- The Release build and 41 synthetic tests cover restart, duplicate names, Unicode, more than ten archived characters, account filters, stale selections, damaged data and retention. No game files are written.
- Offscreen WPF checks exercised checkpoint creation from local files and backup history, slot selection, search, account filtering and comparison. Character restore and duplication remain disabled.

### 2026-12-13 · 1.3 Whole-save recovery preview and disposable undo

- Added a dated comparison of all ten slots and access to history when the live save is missing. Preview preserves damaged files separately as unverified raw bytes. These files are never pruned.
- The disposable replacement procedure verifies the outgoing backup, journals the operation, retains displaced bytes and checks both hashes. Restart distinguishes an unapplied change, a completed replacement and unexpected data without replaying writes.
- Release verification includes 36 synthetic tests and an offscreen WPF check. Tests cover byte-identical recovery and undo across interruptions, competing instances, stale previews, failed protection and journal writes, changed game status, incompatible versions and further play.
- The local Windows x64 build reopened a synthetic manual backup created with milestone 1.1 (`eb7c987`) and exported it with an identical SHA-256.
- **Live replacement and undo remain disabled.** Only synthetic version 260 files in temporary directories were replaced. Players can preview and export verified copies. In-game compatibility remains unverified.

### 2026-12-13 · 1.2 Automatic backups and retention

- Added opt-in scheduling, last capture and failure status, and retry per Steam account. ERSM checks on enable, startup, play intervals and confirmed exit while the app is open.
- Defaults are five minutes and 30 automatic versions. Cleanup protects manual, pinned and named records, keeps shared snapshots and pauses on unreadable metadata. Existing manual backups remain readable.
- The Release build and 26 synthetic tests include simulated game states and time, overlapping triggers, restart, account isolation, retry and retention. No live replacement is enabled.

### 2026-12-13 · 1.1 Verified manual backups

- Added **Back up now**, per-account history, roster previews, disk use and verified export. Each manual capture has a separate record. Identical content shares one snapshot. No manual records expire.
- The Release build and 20 synthetic tests cover restart, identical export, changed and locked sources, wrong accounts, damaged snapshots, incomplete records and simulated disk exhaustion.
- Game files and their .bak copies remain untouched. Export requires a new file outside the game folder. Local storage alone cannot protect against drive failure.

### 2026-12-13 · Read-only character dashboard

**Added**

- ERSM discovers Windows Steam profiles and reads all ten slots in game order. It checks the save layout, account and twelve entry checksums, and ignores leftover data in inactive slots. (`669277f`)
- The desktop dashboard shows character names, levels, playtime, empty slots and game status. Players can switch profiles, inspect local saves and backups with Ctrl+O, and refresh with F5. (`79388f3`)

**Fixed**

- Opening a save for inspection now allows the game and Steam to write or replace the file while ERSM reads it. Added a regression test for shared access. (`9135e78`)

**Verification and limits**

- All 14 automated tests passed. Local checks on save formats 251 and 260 matched the stored roster summaries and left both file hashes unchanged.
- In-game verification is pending. This build can inspect existing backups. Creating backups, restoring characters and editing saves remain planned.

**Documentation**

- Established the project plan and AI commit conventions. (`804199e`)
- Documented the dashboard controls and Windows build steps. (`73ab0ee`)
- Defined the implementation order and acceptance checks for backups, character management and advanced editing. (`6ed68c5`)
- Added this change history and made updating it part of the milestone workflow.

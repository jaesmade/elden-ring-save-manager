# ERSM · Elden Ring save editor

ERSM is an offline editor for Windows Steam saves. The player opens a save, chooses a slot, previews changes and exports a new file or explicitly applies the edit to the selected Steam profile. Backup scheduling, snapshots, retention, checkpoints, a character archive and recovery are outside the product scope.

See the [usage guide](README.md) for available controls. Track completed work in [CHANGELOG.md](CHANGELOG.md) and commit each tested milestone following [AGENTS.md](AGENTS.md).

**Current priority — Phase 4, world progress.** Verify Graces, fragments and fog before enabling Steam writes. Phase 3 in-game checks and expanded item coverage remain open. In-game slider mapping, additional appearance presets and more class combinations are low priority.

**Character workspace implemented** — The [gilded sidebar](README.md#navigate-the-editor) combines the tools in one draft with optional compact tables and a light theme. The [design study](docs/navigation-study.html) and [original plan](docs/ui-overhaul.md) record the alternatives. Follow up with high-DPI checks and direct links from review rows to the affected tool.

## 1. Roster editing · implemented for version 260

- ERSM stores only display preferences between sessions. In-place editing uses a labeled Steam action in the preview. Local files remain export-only.
- Use the selected Steam save or a file opened from disk as the starting point. Support repeated edits by reopening an exported file.
- Keep same-account character copy, swap, move and single-character package import and export directly on the roster. Offer empty slots first. Name the affected slot on replacement and deletion buttons. Identify duplicates by file and slot number.

Synthetic checks cover copying, swapping twice and importing an exported character. The player confirmed basic copy and deletion in game. Check the remaining cases on disposable saves.

### Extend v251 to v260 migration coverage

The player confirmed migration in game. Check more builds, DLC combinations and v251 slots with older version history. Compare progress, inventory, appearance, DLC access and an untouched character. Verify subsequent copy and package export after the game updates the slot. Keep other version pairs disabled until tested.

## 2. Create and delete characters

### Delete · confirmed in game

The player confirmed character deletion in game. ERSM clears only the occupancy flag and recomputes the global checksum. For additional verification, compare disposable version 260 saves before and after in-game deletion with the [comparison tool](README.md#compare-a-disposable-in-game-deletion). Verify inactive data, load-screen profiles and checksums. Validate the last-character case separately.

Show the slot number, name, level and playtime before confirmation. Export a roster with that slot free. Test duplicate names, cancellation, stale inputs and a full roster. Load the export, reuse the slot, save and reopen without changing other characters.

### Create · native v260 creation confirmed in game

The player confirmed native creation in game. The [creation workflow](README.md#create-a-character) generates 38 supported combinations across twelve classes without a donor. Native and sample-based creation both support explicit writes to a selected Steam profile and export to a new file. Local files remain export-only. Confirm the Steam workflow in game and check an untouched character.

The [creation comparison tool](README.md#compare-fresh-characters) verifies generated player data, equipped IDs and load-screen profiles for all twelve captured class IDs. Its optional checks cover the item table, equipment references, quantities, projectiles, empty storage, gestures, initial region and active item history. The desktop draft and independent appearance check generate Warrior, Truth-Seeker and Aristocrat for both body types at all three ages. Checks without `--appearance` take appearance data from the sample. The initializer still uses observed option codes, item allocation and inventory order.

The native generator uses one observed set of initial world parameters per class. It constructs the menu, fog mask, tutorial data, event flags, area blocks, position, offline lists, seven unlit Sites of Grace, environment, version history, activity, DLC flags and player checksums. It sets playtime to zero. Validate independent starts across other profiles and DLC configurations, including event variants and the initial clock.

The editor checks each staged addition against the previous save. It verifies the observed slot index, the new starting profile and preservation of other slots. It rejects changes after the profile table. Investigate the differences in that area in in-game captures and confirm the slot index on other installations.

For the next comparison, retain the exported save and a copy after the game has loaded and saved the same slot. Compare menu and world state, equipment, character identity and the slot tail. Expand the catalogue only with verified classes, appearance presets and keepsakes.

### Native creation · twelve classes and all keepsake types available

- All nine keepsakes and **None** are available on Type A, Young Vagabonds with the Warrior preset. The Warrior class retains Golden Seed. Confirm the generated keepsake starts in game, particularly pot crafting flags, key quantities, quick items and equipped talismans. Expand to other combinations only after verification.
- Hero, Astrologer, Prophet, Prisoner, Confessor, Idus Knight and Heavy Knight now support Type A, Young, Warrior appearance and no keepsake. Confirm the generated starts in game, including memorized spells, both knights' gear and an untouched character.
- Keep the picker limited to verified combinations. Check that selections survive review, saving and reloading without a sample folder.

### Low priority · custom looks and creation combinations

Resume slider mapping, additional presets and class, body, age and keepsake combinations after the higher-priority character editing work. The capture instructions below are for that later work.

The editor, draft, export and [read-only comparison](README.md#compare-a-facial-slider) support single-byte facial structure fields. Synthetic tests cover the pipeline. **Customize looks…** stays hidden until the first in-game mapping is verified. Native creation remains independent of a sample folder.

#### First capture and field mapping

Use one disposable v260 save, suggested filename `20_CustomLooks.sl2`. Create four fresh Vagabonds with Type A, Young, Warrior appearance and no keepsake. Reapply those defaults before each character. Leave voice, colors and all other controls unchanged. Use the **same numeric nose slider** for all three edits.

| Suggested name | Change from the preset |
| --- | --- |
| NoseDefault | None. Record the default slider value. |
| NoseLow | Set the slider to its minimum. |
| NoseHigh | Set it to its maximum. |
| NoseCheck | Choose 73 or another value between the extremes that differs from the default. |

Record the exact in-game label, displayed values, slot numbers, build and DLC. Note any other control the game adjusts automatically. Keep the save and screenshots out of Git. These captures are development inputs only.

1. Run the read-only `--looks` check with the four slots and displayed values. It predicts the fourth face using the baseline and the two extremes. Investigate any linked changes before enabling the control.
2. Record each proven control's label, range, step, preset default, encoding, linked fields and supported combinations. Expose it only for verified combinations. Repeat with a second body type or preset before extending support.

#### Editor and generation · implemented for synthetic controls

- Pair each slider with an exact numeric input, keyboard controls, the preset value and an individual reset. Include **Reset all**, **Apply to draft** and **Cancel**. Show changed values in **Copy build** and the creation review. Recheck compatibility when the class, body, age or preset changes and warn before discarding edits.
- Store validated overrides separately from the base preset in `CharacterDraft`. Carry an immutable copy through `CreationPreview` into `V260NativeStart`. Apply them in `V260Appearance` before producing the slot and load-screen face. Sample-based creation keeps its existing appearance.
- Keep default verification strict. For custom drafts, compare the staged slot and profile against the reviewed values and reject unexpected differences, including changes to the appearance trailer. Preserve the existing roster, world and checksum checks.

#### Release checks and expansion

- Test minimum, maximum, intermediate and invalid values, cancel, reset, preset changes and multiple edits. With the same random header, an untouched or reset draft must match the original preset output byte for byte. Test that a mismatch in either face copy fails verification.
- Validate a custom export offline. Check the load-screen portrait, the slider in game and an untouched slot, then save and reload. Enable direct Steam creation for confirmed custom combinations after this check. Existing preset-only Steam creation stays available throughout.
- Add more facial features, body proportions and skin, hair and eye colors in small verified groups. Use the existing color swatches for live feedback. Check linked eyes, brows and facial hair before offering independent adjustments. Treat hairstyles and other discrete choices as selectors. A rendered 3D face preview is a separate milestone.

## 3. Edit an existing character · verification pending

**Implemented — name and held rune editing.** Choose **Edit** on an occupied v260 slot. The workspace compares the original and proposed name, held balance and lifetime earnings. Reset either field independently and export or apply the reviewed changes together. The reader walks variable-length sections to verify the character and owner. The writer checks the exact allowed ranges for each edit. An unchanged draft produces byte-identical output.

**Implemented — [attributes and level](README.md#edit-attributes-and-level).** All twelve classes support manual allocation, redistribution and a target level. Generated starts cover all class minimums, every legal target level, derived stats, dependent checksums and combined changes. No sample folder is needed. Verify an exported character in game, including level changes in both directions, redistribution at a fixed level, partially depleted bars, lifetime earnings and a second untouched slot. Expand support for equipment effects only when their calculations are known.

**Implemented — [inventory](README.md#edit-inventory).** Search, add, edit and remove 201 supported base-game goods in carried inventory and storage. Generated characters cover stacked goods in both locations, equipment links, history, auto-refill, full storage and unrelated byte preservation. Verify an exported character offline through a rest, save and reload. Check consumption and auto-refill, reacquisition after removal, equipment links and an untouched slot. Expand to ammunition, DLC goods and other item types as their constraints are verified.

**Optional rune verification.** The two player checksums and the lifetime copy in the profile matched all 159 occupied slots in the first 20 captures. Two saves of the same character show an increase of 4,334 in both fields. The [rune comparison](README.md#compare-rune-captures) also accepts a purchase capture to check a decrease.

1. Keep one character in the same slot. Copy the save after quitting at each step. Use `21_Runes_Before.sl2`, `22_Runes_Gain.sl2` after using a Golden Rune and `23_Runes_Spend.sl2` after one merchant purchase. Record each displayed balance. Keep level, gear and attributes fixed and avoid combat and death.
2. Compare the three saved balances and totals. Check that spending reduces only the held amount. Verify a separate edited export offline, check the name, status, inventory and a second character, then save and reload.

| Milestone | Player controls | Checks |
| --- | --- | --- |
| Identity | Rename implemented. Appearance editing deferred. | Respect encoded name length and valid appearance values. Synchronize the load-screen profile. |
| Runes | Add and set implemented. Controlled purchase and in-game reload checks pending. | Preview both balances, reject overflow and verify the lifetime copy and player checksums. |
| Stats | Eight attributes and level implemented. In-game reload pending. | Enforce class minimums, caps and point allocation. Review level, HP, FP, stamina and lifetime rune totals together. |
| Inventory | Supported stackable goods implemented. In-game reload pending. | Verify live quantities and auto-refill. Check ownership, stack limits and special restrictions before adding new categories. |
| Spells | [Sorceries and incantations](README.md#edit-spells), the seven legendary spells, ownership, memory order and active selection implemented. | Verify multi-slot spells, Moon of Nokstella, both schools, DLC availability and collection progress after an offline save and reload. |
| Spirit Ashes | [Add, remove and reinforce summons](README.md#edit-spirit-ashes) in inventory and storage, including all six legendary ashes. | Verify summoning, upgrading at Roderika, quick items, pouch, storage and legendary progress after saving and reloading an offline export. Check DLC summons separately. |
| Equipment | [Gear additions and editing](README.md#edit-equipment), both legendary sets, weapon upgrades, armor variants, Ashes of War, affinities, ammunition slots and talisman replacement, equipping and removal from slots implemented. In-game reload pending. | Check duplicate weapons, armor, skills, affinities, talisman bonuses, equipped slots, upgrades and the load-screen profile offline. |

**Equipment follow-up.** Check new gear and attachments after resting and reloading a disposable export. Verify both legendary collections, fixed skills and acquisition progress after an in-game save. Steam achievement behavior remains unverified. Exercise a replacement Ash, a cleared skill, stored upgrades and a second untouched character. Check talisman variants, combined resource bonuses and spell slots with Moon of Nokstella. Confirm both expansion and base-game behavior. Future work includes loose Ash selection, storage transfers and additional equipment effects.

## 4. Edit world progress · active

Provide a region selector, search and a preview of exactly what will unlock. Allow individual selections and bulk actions scoped to supported regions.

- **[Sites of Grace](README.md#unlock-sites-of-grace)** — Implemented for export. Search and select individual sites, filtered regions or all eligible sites. Compare controlled captures before and after discovering The First Step. Verify fast travel and reload on a disposable copy, then check DLC regions, boss prerequisites and the Leyndell transition. Keep both capital phases read-only until verified.
- **Map fragments** — Implemented for export across 24 regions. Check map tab access and expanded bounds after reload. Verify surface, underground and supported DLC regions separately.
- **Fog of war** — Implemented for export by region. Verify shared surface and underground cells and separate DLC coverage in game.

Establish each mapping with controlled before-and-after comparisons. Test already unlocked entries, mixed selections and unsupported regions. Check the map, travel menu and unaffected progression after reloading.

## Verification for every edit

1. Bind the preview to the file path, SHA-256, Steam ID, version and selected slots. Check the game is closed and ask the player to wait for Steam Cloud. Reject stale inputs, incompatible accounts and unsupported layouts.
2. Stage a new file. Preserve unknown data, update affected integrity fields and compare against an operation-specific list of permitted byte ranges. Reopen and verify the roster and checksums. Exports must use unused paths. For confirmed Steam edits, recheck the game and current hash before replacement and verify the installed and displaced files.
3. Run the [Release build and synthetic tests](README.md#development). Cover invalid inputs, boundaries, interrupted exports and unchanged unrelated slots.
4. On disposable offline saves, load the changed character and an untouched one, save, quit and reload. Record game build, format, DLC and operation. Keep unverified fields disabled and distinguish synthetic coverage from in-game results. Keep player data out of Git.

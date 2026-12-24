# ERSM · Elden Ring save editor

ERSM is an offline editor for Windows Steam saves. The player opens a save, chooses a slot, previews changes and exports a new file or explicitly applies the edit to the selected Steam profile. Backup scheduling, snapshots, retention, checkpoints, a character archive and recovery are outside the product scope.

See the [usage guide](README.md) for available controls. Track completed work in [CHANGELOG.md](CHANGELOG.md) and commit each tested milestone following [AGENTS.md](AGENTS.md).

## 1. Roster editing · implemented for version 260

- Edits run without application storage. In-place editing uses a single labeled Steam action in the preview. Local files remain export-only.
- Use the selected Steam save or a file opened from disk as the starting point. Support repeated edits by reopening an exported file.
- Keep same-account character copy, swap, move and single-character package import and export directly on the roster. Offer empty slots first. Name the affected slot on replacement and deletion buttons. Identify duplicates by file and slot number.

Synthetic checks cover copying, swapping twice and importing an exported character. The player confirmed basic copy and deletion in game. Check the remaining cases on disposable saves.

### Extend v251 to v260 migration coverage

The player confirmed migration in game. Check more builds, DLC combinations and v251 slots with older version history. Compare progress, inventory, appearance, DLC access and an untouched character. Verify subsequent copy and package export after the game updates the slot. Keep other version pairs disabled until tested.

## 2. Create and delete characters

### Delete · confirmed in game

The player confirmed character deletion in game. ERSM clears only the occupancy flag and recomputes the global checksum. For additional verification, compare disposable version 260 saves before and after in-game deletion with the [comparison tool](README.md#compare-a-disposable-in-game-deletion). Verify inactive data, load-screen profiles and checksums. Validate the last-character case separately.

Show the slot number, name, level and playtime before confirmation. Export a roster with that slot free. Test duplicate names, cancellation, stale inputs and a full roster. Load the export, reuse the slot, save and reopen without changing other characters.

### Create · native v260 exports and verified starting saves

The [creation workflow](README.md#create-a-character) generates 22 supported combinations without a donor. Native creation exports a new file only. The optional sample mode preserves the selected same-account start and still supports explicit Steam edits. Confirm a native export in game, save, reload and check an untouched slot before enabling direct native Steam writes. Verify the name of keepsake code 3 before labeling it.

The [creation comparison tool](README.md#compare-fresh-characters) verifies generated player data, equipped IDs and load-screen profiles for seven observed class IDs. Its optional checks cover the item table, equipment references, quantities, projectiles, empty storage, gestures, initial region and active item history. The desktop draft and independent appearance check generate Warrior, Truth-Seeker and Aristocrat for both body types at all three ages. Checks without `--appearance` take appearance data from the sample. The initializer still uses observed option codes, item allocation and inventory order.

The native generator uses one observed set of initial world parameters per class. It constructs the menu, fog mask, tutorial data, event flags, area blocks, position, offline lists, seven unlit Sites of Grace, environment, version history, activity, DLC flags and player checksums. It sets playtime to zero. Validate independent starts across other profiles and DLC configurations, including event variants and the initial clock.

The editor checks each staged addition against the previous save. It verifies the observed slot index, the new starting profile and preservation of other slots. It rejects changes after the profile table. Investigate the differences in that area in in-game captures and confirm the slot index on other installations.

For the next comparison, retain the exported save and a copy after the game has loaded and saved the same slot. Compare menu and world state, equipment, character identity and the slot tail. Expand the catalogue only with verified classes, appearance presets and keepsakes.

## 3. Edit an existing character

Open **Edit character** on an occupied slot. Show current and proposed values side by side, including derived changes. Support resetting individual fields, cancelling all changes and exporting several validated edits together. Start with a lossless reader and writer for variable-length character data. A no-op must produce byte-identical output.

| Milestone | Player controls | Checks |
| --- | --- | --- |
| Identity | Rename and change appearance | Respect encoded name length and valid appearance values. Synchronize the load-screen profile. |
| Runes | Add runes or set the held balance | Preview the resulting balance, reject overflow and distinguish held runes from lifetime totals. |
| Stats | Edit the eight attributes and review level, HP, FP and stamina | Enforce class minimums, caps and level allocation. Recalculate dependent values together. |
| Inventory | Search for an item, add it, adjust quantity or remove it | Validate game and DLC item IDs, stack limits, unique items, storage capacity and inventory references. |
| Equipment | Equip owned items and change supported upgrades | Check slot compatibility, upgrade paths, inventory links and profile fields. |

## 4. Edit world progress

Provide a region selector, search and a preview of exactly what will unlock. Allow individual selections and bulk actions scoped to supported regions.

- **Sites of Grace** — Unlock selected graces and verify travel availability. Keep unrelated quest, boss and story flags intact.
- **Map fragments** — Reveal selected map regions. Verify surface, underground and supported DLC regions separately.
- **Fog of war** — Clear fog for selected areas independently of map fragments where supported. Document shared state where the game links them.

Establish each mapping with controlled before-and-after comparisons. Test already unlocked entries, mixed selections and unsupported regions. Check the map, travel menu and unaffected progression after reloading.

## Verification for every edit

1. Bind the preview to the file path, SHA-256, Steam ID, version and selected slots. Check the game is closed and ask the player to wait for Steam Cloud. Reject stale inputs, incompatible accounts and unsupported layouts.
2. Stage a new file. Preserve unknown data, update affected integrity fields and compare against an operation-specific list of permitted byte ranges. Reopen and verify the roster and checksums. Exports must use unused paths. For confirmed Steam edits, recheck the game and current hash before replacement and verify the installed and displaced files.
3. Run the [Release build and synthetic tests](README.md#development). Cover invalid inputs, boundaries, interrupted exports and unchanged unrelated slots.
4. On disposable offline saves, load the changed character and an untouched one, save, quit and reload. Record game build, format, DLC and operation. Keep unverified fields disabled and distinguish synthetic coverage from in-game results. Keep player data out of Git.

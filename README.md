# ERSM · Elden Ring Save Editor

ERSM edits character rosters in Windows Steam saves. Create, rename, copy, move, swap, delete, import or export characters. Apply an edit to the selected Steam save or export a separate file.

**Experimental.** ERSM edits PC save version 260 and can [migrate a v251 character](#migrate-a-v251-character) into it. The editor checks the Steam account, save layout, selected slot versions and entry checksums. Use disposable offline saves. Other readable versions are view-only. Console and modded formats are outside the current scope.

## Open a save

On Windows x64, copy and run **ERSM.exe**. The compressed executable includes the .NET 10 runtime and WPF. No installer or separate .NET download is required. The runtime extracts native libraries under `%TEMP%\.net\ERSM` by default. Display preferences stay in your Windows profile.

- Select a Steam account under **Save sources**. ERSM scans `%APPDATA%\EldenRing` for numbered account folders containing `ER0000.sl2`.
- Choose **File → Open save** (Ctrl+O) to work on a local `.sl2` or `.bak` file, including a previous export.
- Choose **File → Refresh** (F5) to rescan and reload the roster. If a file changes after preview, refresh and review the edit again.

**Checksums valid** means all twelve PC save entries match their stored checksums. The roster uses the load-screen summaries described in the [community save format reference](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/).

## Navigate the editor

**Settings** lets you enable **Compact tables** and **Light theme** independently. **Show playtime seconds** controls the roster and character header. ERSM saves these three options automatically in `%LOCALAPPDATA%\ERSM\settings.json` and restores them at startup. **Help** includes shortcuts and offline editing guidance.

Choose **Edit** on the roster. Use the left sidebar to switch tools. On narrower windows, use **Tools** to open the sidebar and Esc to close it. **Ctrl+F** focuses the search box on list pages.

- Switching pages stages your edits in one character draft. Searches and filters follow each tool. Correct invalid inventory values or use **Cancel** to discard changes made on the current visit. Undo history is local to a page visit.
- Choose **Review changes** (Ctrl+R) to see the combined draft and save actions. **Review draft** on a tool page goes to the same review. Return to a tool to make corrections. Navigating and reviewing never writes the file.
- **‹ Characters** returns to the roster. ERSM asks before discarding pending edits. Finish or discard the character draft before opening another save.

## Edit the roster

Close Elden Ring and wait for Steam Cloud to finish. **Keep your own copy of `ER0000.sl2` outside the game folder before testing.** ERSM has no undo. Check the filename, account and slot numbers, especially when names repeat.

| Action | How to use it |
| --- | --- |
| Create | Choose **Create…** on an empty slot and [review a verified start](#create-a-character). |
| Rename | Choose **Edit** on an occupied slot. [Review the name](#rename-a-character) before saving. |
| Held runes | Choose **Edit** to [set the balance or add runes](#edit-held-runes). A name change can be included in the same review. |
| Attributes and level | Choose **Edit → Attributes** to [assign points or choose a target level](#edit-attributes-and-level). Review HP, FP, stamina and rune totals before saving. |
| Inventory | Choose **Edit → Inventory** to [add, change or remove stacks](#edit-inventory) in the carried inventory and storage chest. |
| Equipment | Choose **Edit → Equipment** to [edit weapons, armor, talismans, Ashes of War and affinities](#edit-equipment). |
| Spells | Choose **Edit → Spells** to [add or remove spells and manage memorized magic](#edit-spells). |
| Spirit Ashes | Choose **Edit → Spirit Ashes** to [add summons, set levels and collect legendary ashes](#edit-spirit-ashes). |
| Maps and fog | [Reveal fragments or clear fog by region](#reveal-map-fragments-and-clear-fog) in an export. |
| Sites of Grace | Choose **Edit → Sites of Grace** to [unlock travel destinations in an export](#unlock-sites-of-grace). |
| Copy | Choose **More → Copy character…** or **Copy here**. Pick **This save** or select **Other save** for another v260 save from the same Steam account. Click the character on the left and the destination on the right. |
| Migrate | With both saves listed, select either one and press **Ctrl+M** or use the sidebar migration button. |
| Move or swap | Drag a character onto an empty slot to move it or onto another character to swap them. Press Esc to cancel. Press **Ctrl+Shift+S** to choose both slots by keyboard. |
| Export a character | Choose **More → Export character…** beside a character to write a new `.ersmchar` package. It contains that slot, its load-screen profile, Steam ID and format metadata. Keep it private. |
| Import a character | Choose **Import character** and open a trusted version 1 `.ersmchar` package from the same account. Review the proposed slot. Package checksums detect corruption but cannot authenticate the author. |
| Delete | Choose **More → Delete slot…** and review the proposed roster. **Delete Steam slot** immediately marks the indicated slot empty. Inactive character data and the profile remain until reuse. |

Copies and imports suggest an empty slot when available. A full roster requires an explicit choice. Check the character name and number on the preview before using **Replace Steam slot**.

- **Save to Steam**, **Create in Steam slot**, **Rename in Steam slot**, **Update Steam slot**, **Replace Steam slot** and **Delete Steam slot** write to the selected account's `ER0000.sl2` immediately. Hover over the button for the path. Character edits ask for confirmation of the Steam destination. Other roster actions use their existing review buttons without an extra prompt. The roster refreshes automatically after a successful edit. ERSM leaves the game's `.bak` alone.
- **Export new save** writes a separate file. Choose an unused `.sl2` filename outside the EldenRing directory. Files opened through **Open save** always use this mode.

If ERSM reports a verification failure after replacement, close the dialog, avoid launching the game and inspect the indicated `.previous` file and the current save. A successful edit removes the temporary previous file.

### Rename a character

Choose **Edit** and type a new name. Compare **Current** and **Proposed** and check the slot number. The limit is 16 UTF-16 units. Some characters use two units. Blank names and control characters are rejected. **Reset** restores the old name and **‹ Characters** lets you discard the draft.

Test **Export new save…** offline first. Check the name on the load screen and in game, then save and reload. In-game confirmation is pending. On a selected Steam profile, **Rename in Steam slot** applies the preview immediately.

The character and save must both be v260. ERSM checks the owner, version history, name and level, then updates the slot and load-screen names and their entry checksums. It checks that all other bytes are unchanged. A v251 character must be loaded and saved by the game before editing.

### Edit held runes

Choose **Edit** on an occupied v260 character. Enter digits without separators. **Set balance** uses the final amount. **Add runes** adds the typed amount to the original save. Switching modes resets the amount. Review **Held runes** and **Lifetime earned** on both sides. Each **Reset** button affects only its own field.

With 500 runes held, adding 200 or setting the balance to 700 increases lifetime earnings by 200. Setting the balance to 300 leaves lifetime earnings unchanged. The editor checks the [held limit of 999,999,999](https://www.gamebyte.com/elden-ring-player-makes-unfortunate-discovery-after-55-hours-of-rune-farming/) and rejects lifetime totals above the unsigned 32-bit limit. It leaves bloodstains, inventory, attributes and level untouched.

ERSM verifies the [two player fields and their checksums](https://elden-ring-save-manager.readthedocs.io/en/stable/technical/save-format/elden-ring/) and the load-screen copy of lifetime earnings. If these checks fail, only renaming remains available. Use **Export new save…** to test offline first. **Update Steam slot** immediately writes both reviewed changes on a selected Steam profile. In-game confirmation is pending.

### Edit attributes and level

Choose **Edit → Attributes** beside an occupied v260 slot. ERSM shows the starting class, each class minimum, the saved points and the proposed points. Use either approach.

- Leave **Target level** blank and change any of the eight values. The proposed level follows the [attribute total](https://github.com/oisis/EldenRing-SaveForge/blob/main/spec/26-parameter-reference.md). To redistribute points at the same level, enter the current level as the target.
- Enter a **Target level** from the class starting level through 713. Assign or remove the indicated points yourself, or choose **Spread evenly**. This button adds or removes one point per attribute in display order, repeating as needed and skipping limits. The editor requires the final points to match the target.

Each attribute is limited to 99. **Reset** restores a single attribute. **Reset stats** clears the target and restores all eight saved values while keeping your name and held rune edits.

Review **Current** and **Proposed** before saving. The editor uses the [HP, FP and stamina curves](https://coremined.com/eldenring/soft-caps/) for Vigor, Mind and Endurance. Full bars stay full, and partially depleted bars keep their current amounts up to the new maximum. ERSM accounts for [Scarseal and Soreseal bonuses](https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/equip_stat_bonus.json) and talismans that change maximum [HP](https://eldenring.wiki.gg/wiki/Health), [FP](https://eldenring.wiki.gg/wiki/FP) or [stamina](https://eldenring.wiki.gg/wiki/Stamina). If a bar has an unexplained modifier, remove the relevant effect in game, save and reopen before changing that bar. Other attributes remain editable.

Level changes leave held runes alone. When raising a level, ERSM increases lifetime earnings only if needed to cover the [cost of leveling from the starting class](https://elden-ring.mgame.gg/tools/level-calculator) plus held runes. Lowering a level leaves lifetime earnings intact and grants no refund. The editor checks the [player data, profile and checksums](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/) before writing. An unverified class, attribute block or rune balance disables stat edits.

**In-game confirmation is pending.** Test **Export new save…** offline first. Check the load-screen level, status screen, rune balance and an untouched character, then save and reload. **Update Steam slot** immediately writes all reviewed changes to the selected Steam profile.

### Edit inventory

Open **Edit → Inventory** on an occupied v260 slot. ERSM supports 201 stackable base-game goods, including Golden Runes, upgrade materials, boluses, crafting materials, greases and throwables. Rune items are separate from the held rune balance. Equipment, ammunition, key items, quest items, shared-container recipes and DLC-only goods are outside this catalogue.

1. Use **My items** to edit existing stacks or **Add items** to find missing ones. Search by name, category or ID with **Ctrl+F**. Filter by **Carried** or **Storage**. A stack in each location has its own quantity and limit.
2. Type the new quantity or choose **Max**. **Remove** sets the quantity to zero. Unequip linked items in game before removing them. **Reset** restores one saved quantity and **Reset all** restores every inventory change, including hidden rows.
3. Choose **Review changes** and check each location. **Review draft** returns to the character editor without writing a file. **Cancel** discards changes made since opening the inventory page. Name, rune and attribute changes can be saved at the same time.
4. **In-game verification is pending.** Use **Export new save…** and test a copy offline first. Check the chest, quick items, pouch and a second character. Rest at a grace, save and reload to check auto-refill. **Update Steam slot** writes the reviewed changes directly to the selected Steam save.

ERSM checks [inventory counts, equipment links and acquisition history](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#inventory). New stacks use [item-specific limits](https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data/items/Goods) and [initial refill settings](https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/auto_refill_defaults.json). Existing refill preferences survive removal and reacquisition. Ambiguous stacks are excluded. If the inventory structure cannot be verified, other character edits remain available.

### Reveal map fragments and clear fog

Choose **Edit → Maps and fog** on a v260 character with a supported map menu. Filter by layer or search by name. Choose **Fragments** to reveal map art, expand the visible bounds and clear fog over that region. Underground and Shadow selections also enable their map tabs. This changes map visibility without granting inventory items or unlocking Graces.

Choose **Fog only** to clear the region’s fog without changing map art, bounds or access flags. Surface and underground share a grid. Region rectangles overlap, so adjacent areas can also clear. Selecting all covers the listed footprints only. DLC regions require the expansion marker.

Select individual rows or all available results, review the draft and export a disposable copy. Test the map offline after loading and after saving and reloading. Direct Steam writes are disabled for these unverified edits.

References include [map piece data](https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/map_pieces.py) and [fog grid and bounds](https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/editors/map_unlock.py).

### Unlock Sites of Grace

Choose **Edit → Sites of Grace** on an occupied v260 character. Search by name, area or flag ID. The catalogue includes 314 base-game destinations and another 105 when the save has the expansion marker.

1. Choose **Select site** for one destination. **Select available** adds all eligible results in the current search and region. Clear the search and choose **All regions** for the full set.
2. Review **To unlock**. Selections persist across filters. Remove individual entries or clear the selection. Previously unlocked Graces stay unlocked.
3. Choose **Review draft** and export to a new file. A draft containing Grace changes is export-only. Test travel offline on a disposable copy, quit, reload and check the map again. Early travel can bypass story events.

The editor uses [Grace IDs and region mappings](https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data) and the [event flag block table](https://github.com/Hapfel1/er-save-manager/blob/main/src/resources/eventflag_bst.txt). It adds missing play regions for selected sites. It leaves boss, quest, map fragment and fog flags alone. Known boss prerequisites must already be met. Both versions of Leyndell remain read-only pending verification of the capital transition. Travel availability in game is unverified.

### Edit Spirit Ashes

Choose **Edit → Spirit Ashes** on an occupied v260 slot. Search by name or base ID. The [catalogue](https://github.com/oisis/EldenRing-SaveForge/blob/main/backend/db/data/ashes.go) includes 64 base-game and 20 expansion summons. New expansion summons require the save’s expansion marker.

- Choose **Carried inventory** or **Storage chest**. Select +0 through +10, then choose **Add copy** or **Set level**. **Max** selects +10. Changing the level leaves the other copy alone and spends no runes or Glovewort.
- Level changes preserve verified quick-item and pouch links. To **Remove** a linked copy, unequip it in game first. The editor skips ambiguous records.
- Under **Legendary Ashen Remains**, choose a separate level and select **Add missing**. The batch adds missing copies to carried inventory and skips summons already in either location. The six are Black Knife Tiche, Mimic Tear Ashes, Cleanrot Knight Finlay, Ancient Dragon Knight Kristoff, Redmane Knight Ogha and Lhutel the Headless.
- **Undo** reverses one action, including a whole batch. **Reset Spirit Ashes** restores the original copies and levels. Filter by **Review changes** before choosing **Review draft**.

The recorded count tracks [legendary acquisitions](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#trophyequipdata-0x34). Removing an ash keeps its history. Edits leave the separate character summon level, Revered Spirit Ash Blessing and quest flags alone. Test an exported copy offline before replacing a live save. In-game behavior and Steam achievements await verification.

### Edit spells

Choose **Edit → Spells** on an occupied v260 slot. Search by name or ID and filter by school, legendary status, ownership or pending inventory edits. The [catalogue and memory costs](https://github.com/oisis/EldenRing-SaveForge/blob/main/backend/db/data/spell_memory_slots_generated.go) cover 171 base-game spells and 42 expansion spells. Expansion additions require the save’s expansion marker.

- **Add to inventory** gives the character one copy. **Add and memorize** also places it at the end of the memorized list when enough slots are free.
- **Add missing legendary spells** adds the missing members of the [seven-spell collection](https://github.com/Hapfel1/er-save-manager/blob/main/src/er_save_manager/data/legendary_items.py) to carried inventory. The batch leaves memorized spells alone. One **Undo** reverses the batch.
- **Memorize** uses one to three slots. Capacity starts at two and includes Memory Stones and an equipped Moon of Nokstella. Free enough memory before removing that talisman. The editor leaves stones and casting requirements unchanged.
- **Up**, **Down** and **Activate** change the order and active spell. **Forget** frees memory while keeping the spell in inventory. To discard a copy, forget it first and then choose **Remove from bag**.
- **Reset spells** restores the original ownership and loadout. **Review draft** returns to character review. Saving an acquisition updates [legendary spell progress](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#trophyequipdata-0x34) and preserves spirit ash progress. Removing an existing copy leaves its acquisition history intact.

In-game persistence and Steam achievement unlocks are unverified. Test an exported copy offline before applying changes to Steam.

### Edit equipment

Choose **Edit → Equipment** on an occupied v260 character. Start in **Equipped** or switch to **All owned gear** to find spare weapons and armor. **Ctrl+F** searches by name, ID, skill or slot. The position number distinguishes copies of an item.

- **Add gear…** Search by name or ID, filter by category and choose **Add to inventory**. ERSM selects the new copy in the draft. Weapons start at +0. You can upgrade, customize and equip the new piece before saving.
- **Legendary armaments.** Choose this category in **Add gear…** to see all nine. Use **Add to inventory** for one copy or clear the search and choose **Add missing** to complete the set. The batch skips equipped, carried, stored and pending copies at any upgrade level. One **Undo** reverses the batch. All nine use Somber upgrades to +10 and keep their fixed skills.
- **Legendary talismans.** Choose **Add gear… → Legendary talismans** for the eight-piece set. **Add missing** skips equipped, carried, stored and pending copies. It leaves the armament collection alone. One **Undo** reverses the batch.
- **Talismans.** Choose **Talismans** in the equipment view to see carried and stored copies. **Equip** moves a carried talisman into an unlocked slot and returns the previous item to inventory. **Swap** exchanges two equipped items. **Unequip** leaves the item in the bag. The editor filters known [incompatible variants](https://rankedboost.com/elden-ring/shadow-of-the-erdtree-talismans/) and checks for occupied extra spell slots before removing Moon of Nokstella. It never grants additional pouches.
- **Replace talisman…** Select a single copy, search for a new talisman or tier, then confirm the replacement. It keeps its inventory position and any equipped slot. A stored copy stays in storage. To keep the old item, use **Add gear…** instead. ERSM blocks duplicate additions within the same bag and leaves existing stacks intact.
- **Ash of War and affinity.** Select a compatible weapon, pick a skill and choose one of its allowed affinities. Switching skills selects the new skill’s default affinity. For example, an Uchigatana with Bloody Slash can use Blood or Occult. Changing affinity keeps the upgrade level. **Original skill** removes the Ash and restores Standard affinity.
- **Ash ownership.** ERSM creates a new attached Ash without consuming a loose copy. Replacing or clearing an Ash from the original save returns it to carried inventory. Unsaved skill choices are discarded on replacement. Fixed, unsupported and shared skills cannot be changed. The editor does not grant whetblades or alter quest flags.

- **Equip or swap.** Pick a carried weapon, shield, staff or seal and choose one of six hand slots. **Equip** returns the displaced item to inventory. **Swap** exchanges two equipped items. Armor fits only its own body slot. Arrows and bolts have separate slots.
- **Upgrade.** Select a level or **Max** on a supported weapon. Standard upgrades go to +25 and Somber upgrades to +10. Stored weapons can be upgraded in place. No runes or materials are spent. Existing affinities and Ashes of War are preserved.
- **Alter armor.** Switch between matching regular and altered variants for 81 supported pairs. The piece keeps its position and equipped slot. Both variants remain in acquisition history.
- **Review changes.** Check new items, skills and locations. An upgrade can raise the saved [matchmaking weapon level](https://elden-ring-save-manager.readthedocs.io/en/main/user-guide/character-editor/). Lowering an upgrade later leaves this peak intact. **Undo** reverses the last action in the current equipment page. **Reset equipment** restores the saved gear without discarding inventory or character changes. **Review draft** returns to the character editor.

**Legendary progress.** Adding a legendary weapon or obtaining a legendary talisman through addition or replacement records it in the [character’s trophy data](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#trophyequipdata-0x34). The two counts are independent and include items previously sold or discarded. **Add missing** can replace those items. A second copy leaves the count unchanged. In-game behavior and Steam achievement unlocks are unverified.

With all content enabled, the catalogue includes 487 weapons and shields, 720 armor pieces, 154 talismans (115 base game and 39 expansion) and 116 Ashes of War. Expansion choices follow the [save’s DLC markers](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#dlc-0x32). ERSM cannot verify the installed game files.

Compatibility and upgrade paths use the [weapon and Ash tables](https://github.com/Hapfel1/er-save-manager/tree/main/src/er_save_manager/data/items) and [equipment data](https://github.com/oisis/EldenRing-SaveForge/tree/main/backend/db/data). ERSM checks [equipment links](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#item-and-equipment-blocks), capacity, acquisition history, player checksums and the load-screen profile. If it cannot verify a loadout, other character edits remain available.

**In-game confirmation is pending.** Test **Export new save…** offline before updating Steam. Check the load-screen gear, equipped slots, upgrades, armor, skills, affinities and another character. Verify replaced Ashes in the inventory. Save and reload to confirm the changes persist.

### Migrate a v251 character

1. Back up the v260 save outside the game folder. In **Save sources**, choose **Migrate from v251** on the v260 profile or **Migrate to v260** on the older profile. If several saves match, choose the other file from the menu. To browse manually, use **More → Copy character…** or **Copy here** on the destination and choose **Other save**.
2. Click the source character on the left. Hover over unavailable characters to see why ERSM skipped them. A v251 file can still contain v210 characters.
3. Check the suggested empty slot on the right or click a different destination. For transfers between two accounts you own, verify both Steam IDs and check the ownership box. This is the only checkbox.
4. Choose **Export new save** or use the Steam button. ERSM leaves the source untouched and keeps the destination at v260. It preserves the copied character's v251 data and version history for the game to upgrade.
5. Test offline with the required DLC. Load the character, save, quit and reload. Check progress and an untouched slot. A player verified migration in game. Other builds and DLC combinations remain unverified.

Only v251 to v260 migration supports changing accounts. Downgrades are unsupported. Until the game saves the character in v260 format, you can move, delete or replace the migrated slot. Regular copying and `.ersmchar` export require a v260 character.

## Upgrading from earlier builds

ERSM no longer schedules or creates backups, saves checkpoints, manages retention or provides recovery. Existing files under `%LOCALAPPDATA%\ERSM` are left untouched. You can open an existing full `.sl2` file directly. The editor does not read the old history or checkpoint labels.

## Create a character

Native generation starts with your existing v260 save and an empty slot. No `CreationSamples` folder or donor character is required. The player confirmed native creation in game. The 38 supported combinations across 12 classes use the DLC configuration observed in the fresh starts. Other DLC configurations are untested.

1. Choose **Create…** on an empty slot. Native generation is selected by default.
2. Enter a name up to 16 UTF-16 units and select an available combination. **Copy build** copies a text summary.
3. Choose **Review creation…** to compare both rosters. Check the account and slot number.
4. For a selected Steam profile, **Create in Steam slot** writes the character immediately and refreshes the roster. **Export new save…** creates a separate file and is the only action for files opened through **Open save**.

Check **Unlock all map fragments and clear fog of war** to reveal every supported region and clear the entire fog grid, including gaps between fragments. This option leaves Sites of Grace unchanged and requires **Export new save…** pending in-game verification. Leave it unchecked for a normal start.

Native starts have zero playtime, fresh random header words and fixed starting parameters per class. ERSM builds the inventory, appearance, map, world and slot tail in memory. It sets the owner from the destination, computes the [player checksums](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#playergamedatahash-0x80) and leaves unused storage zeroed. Both modes update the profile, occupied flag, selected slot index and entry checksums.

**Optional sample mode.** Choose **Use sample folder…** to select trusted fresh v260 saves from this Steam account. The form shows verified combinations present in those saves. The new character inherits the selected start's world, menu, recorded playtime and unknown fields. Choose **Use native** to return to independent generation.

| Starting class | Body | Preset | Age | Keepsake |
| --- | --- | --- | --- | --- |
| Vagabond | A | Warrior | Young | None or any of the nine keepsakes |
| Vagabond | A | Warrior | Mature or Aged | None |
| Vagabond | B | Warrior | All three | None |
| Vagabond | A or B | Truth-Seeker or Aristocrat | All three | None |
| Warrior | A | Warrior | Young | Golden Seed ×1 |
| Bandit | A | Warrior | Aged | None |
| Samurai or Wretch | A | Warrior | Young | None |
| Hero, Astrologer, Prophet, Prisoner or Confessor | A | Warrior | Young | None |
| Idus Knight or Heavy Knight | A | Warrior | Young | None |

For all ten choices, select **Vagabond → Type A → Young → Warrior**. Changing any of these fields filters the available keepsakes, so check your selection before saving.

| Starting placement | Keepsake and quantity |
| --- | --- |
| Equipped talisman | Crimson Amber Medallion ×1 or Shabriri's Woe ×1 |
| First quick item | Lands Between Rune ×1, Fanged Imp Ashes ×1, Bewitching Branch ×5 or Boiled Prawn ×5 |
| Carried item | Golden Seed ×1 |
| Key items | Cracked Pot ×3 or Stonesword Key ×2 |

The preview uses the [base class tables](https://www.pushsquare.com/guides/elden-ring-best-starting-class-for-all-playstyles) and [character creation choices](https://eldenring.wiki.gg/wiki/Character_Creation) as references. It lists hand-held equipment and memorized spells. See the [Idus Knight equipment reference](https://eldenring.wiki.gg/wiki/Silver_Grooved_Set) and [Heavy Knight weapon reference](https://www.gamesradar.com/games/action-rpg/elden-ring-new-weapons-armor-tarnished-edition/). Use the same game content as the captured starts. The editor cannot verify what content your game has installed.

## Development

Use Windows and the .NET 10 SDK. From the repository root, run the following commands in PowerShell.

~~~powershell
dotnet build ERSM.slnx -c Release
dotnet test ERSM.slnx -c Release --no-build
dotnet run --file tests/DropdownSmoke.cs -c Release
dotnet run --file tests/AttributeSmoke.cs -c Release
dotnet run --file tests/InventorySmoke.cs -c Release
dotnet run --file tests/EquipmentSmoke.cs -c Release
dotnet run --file tests/WorkspaceSmoke.cs -c Release
dotnet run --project src/Ersm.Desktop -c Release --no-build
~~~

To publish the self-contained Windows x64 executable, use a fresh output folder. Publishing into a folder from a previous multi-file build can leave old DLLs and debug files behind.

~~~powershell
dotnet publish src/Ersm.Desktop -c Release -o artifacts/ERSM
~~~

Distribute only `artifacts/ERSM/ERSM.exe`. To check a release, run the executable alone in an empty folder and verify the roster opens. Normal development builds still use the installed runtime.

The automated tests create temporary synthetic saves. The dropdown check uses an interactive Windows desktop and sends mouse events to offscreen creation and swap windows with synthetic data. See [CHANGELOG.md](CHANGELOG.md) for completed changes, [PLAN.md](PLAN.md) for upcoming milestones and [AGENTS.md](AGENTS.md) for the commit workflow.

Close the game for `AttributeSmoke.cs` and `InventorySmoke.cs`. Both generate temporary Vagabonds. The first checks input validation, level distribution, resets and the narrow layout. The second checks search, carried and stored items, protected stacks, review, cancellation and independent resets. For an optional check on a disposable v260 save, run `dotnet run --file tests/CharacterEditSmoke.cs -c Release -- sample.sl2` to reopen a temporary combined name and rune export for each occupied slot. The script verifies the source hash and removes its exports.

`WorkspaceSmoke.cs` checks changing theme and density with a mixed draft, returning to filtered tools, reviewing changes and using the narrow layout.

`EquipmentSmoke.cs` uses a generated starting loadout to check new gear, both legendary collections, talisman replacement and removal from slots, weapon upgrades, swaps, armor variants, skill and affinity selection, undo, search, review and reset without accessing a player save.

### Compare rune captures

Use the same character, slot and level for a baseline, a single rune gain and an optional purchase. Supply the slot followed by each file and its observed held balance. Replace these example values with the numbers shown in game.

~~~powershell
dotnet run --file tools/CompareRunes.cs -c Release -- 1 before.sl2 500 gain.sl2 700 spend.sl2 600
~~~

The read-only check compares the displayed balances, predicted lifetime totals, profile copies and player checksums. The files must belong to the same account and be in chronological order.

### Compare keepsakes

Run the read-only report on a disposable v260 save containing fresh characters. It checks both copies of the class, body and keepsake codes and reports candidate items, quantities, inventory order and acquisition history. It skips empty slots and characters with over 38 seconds of playtime. The report can inspect unfamiliar codes without enabling them in the editor.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --keepsakes artifacts/CreationSamples/18_Keepsakes.sl2
~~~

Compare characters with identical starting settings apart from name and keepsake. The report excludes standard flasks, weapons and armor. A candidate alone cannot prove which option granted an item. The captured Warrior has code 3, one item with handle `0xB000271A` and a matching history record. The [item ID list](https://github.com/Deskete/EldenRingResources/blob/main/ITEM%20IDS%20Elden%20Ring.txt) identifies goods ID 10010 as Golden Seed.

### Compare a facial slider

Use the [four-character capture instructions](PLAN.md#first-capture-and-field-mapping) for a disposable v260 save. Run the read-only comparison with four `slot=value` pairs in preset, minimum, maximum and independent check order. Replace the example numbers with the actual slot numbers and displayed values.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --looks artifacts/CreationSamples/20_CustomLooks.sl2 1=118 2=0 3=255 4=73
~~~

The tool checks fresh Type A, Young Vagabonds with Warrior appearance, default voice and no keepsake. It looks for one directly stored structure byte, predicts the fourth face and verifies each load-screen profile, the complete appearance block and starting world. A linked change or a mismatch fails the check. The result is a candidate for development. The editor only shows controls registered for a tested native start. No in-game slider has been registered yet.

### Compare fresh characters

To check one fresh v260 character against the observed starting defaults, run the read-only verifier with the occupied slot number.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 02
~~~

The verifier walks the variable-length item and projectile lists. It takes the name, class and option codes, elapsed time and appearance from the character entry. It rebuilds the player block, equipped item IDs and load-screen profile in memory and checks them byte for byte. Exit code 0 means those regions matched. Code 1 reports a mismatch, unsupported input or invalid save. An ordinary character with progress can differ from the starting defaults.

Use `--appearance` with a preset and age to generate the default appearance independently for the slot's body type. An age alone selects Warrior. The check covers the full 303-byte slot structure, including override settings, and the 288-byte load-screen copy. The [save format reference](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#appearance-facedata) describes the field layout.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 02 --appearance Mature
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 10 --world --appearance Truth-Seeker Young
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 09 --world --appearance Aristocrat Mature
~~~

Preset and age names are case-insensitive. The verifier reads the body type from the slot and assumes default sliders. Specify the actual slot number when checking several characters in one save.

Use a preset name and age to check a specific appearance. Numeric checks such as `--appearance 11` accept any verified default for that body and model if the full slot appearance and profile match. Type B Warrior and Aristocrat share models 10–12, so use `--appearance Aristocrat Mature` to require Aristocrat specifically.

| Preset and age | Type A (body code 1) | Type B (body code 0) |
| --- | --- | --- |
| Warrior Young | 0 | 10 |
| Warrior Mature | 1 | 11 |
| Warrior Aged | 2 | 12 |
| Truth-Seeker Young | 140 | 140 |
| Truth-Seeker Mature | 141 | 141 |
| Truth-Seeker Aged | 142 | 142 |
| Aristocrat Young | 110 | 10 |
| Aristocrat Mature | 111 | 11 |
| Aristocrat Aged | 112 | 12 |

Add `--inventory` for a stricter check of the 5,120 item records, equipped references, starting inventory, projectile list and empty storage.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 02 --inventory
~~~

The inventory check covers all twelve classes with the keepsake combinations listed above. For later captures the checker recovers item positions from the table, then regenerates and compares the equipment links, attachments, spell slots, records, quantities and counters. Native generation uses a fresh first-cycle allocation. The keepsake report excludes known starting spells.

Use `--history` in place of `--inventory` to include all inventory checks plus the starting gestures, initial region and active item history.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 02 --history
~~~

The history check recognizes the observed fresh v260 layout. It compares the number of active entries and their sorted item IDs, counting duplicate equipment once. It ignores unused records after that count. A match does not verify event flags or prove that a complete character will load.

Use `--world` to include the history checks and compare the starting map, tutorial block, event flags, five area blocks, position, offline data, weather and time. Append `--appearance` with the chosen age to also check a generated face.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- --verify-start fresh.sl2 02 --world --appearance Young
~~~

The world comparison is experimental. It checks the full event block against observed combinations, including six additional flags on the Cracked Pot start. It also reads and bounds the variable lot, spawn coordinates, heading, weather timer and clock from the capture. See the [save format reference](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#event-flags) for the layout and flag bit order.

The check also reconstructs the [NetMan block](https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#netman) for a fresh offline start. It expects empty message lists and seven distinct, unlit Sites of Grace in any order. Online activity, unseen variants or a later in-game time may fail this check even on a valid save. Use `--history` to skip world verification. Global settings and the slot tail after world time remain outside the comparison.

Use disposable offline v260 copies from the same account. Capture a baseline with an empty slot, then create a character in game, quit and capture the result. Repeat from the same baseline with only one choice changed, such as the name. Record the game build, DLC, slot and choices. Keep saves and reports out of Git.

For an isolated addition, compare the saves immediately before and after character creation. Specify the newly occupied slot.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- before.sl2 after.sl2 10 --roster
~~~

The experimental roster check verifies the new starting profile and the observed zero-based slot index. It requires the other nine entries, occupancy flags and profiles to remain byte-identical. It also checks the header, regulation data and global data preceding the roster apart from the checksum and slot index. Exit code 0 means these checks passed. The tool reports the number of changed global bytes after the profiles separately. Their meaning remains unverified. Use `--verify-start` for individual characters if several slots changed.

To inspect all byte differences, use the CSV comparison modes.

~~~powershell
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- empty.sl2 first.sl2 03
dotnet run --project tools/Ersm.CompareCreation -c Release --no-build -- first.sl2 second.sl2 03 --variants
~~~

The first comparison requires an empty slot becoming occupied. The second requires two occupied slots at the same position. The tool verifies checksums and reports contiguous changes as CSV with absolute hexadecimal offsets and decimal lengths. Exit code 0 means changes stayed within the selected entry, flag, profile and global checksum. Code 2 flags other changes for review. Code 1 means verification failed. Repeat identical choices to identify incidental differences such as playtime before interpreting offsets.

### Compare a disposable in-game deletion

Use two stable copies of a version 260 Steam save from the same account, captured immediately before and after a single in-game deletion. Supply the original slot number, even when two characters have the same name. Keep personal saves out of the repository.

~~~powershell
dotnet run --project tools/Ersm.CompareDeletion -c Release -- before.sl2 after.sl2 03
~~~

The tool reads both files without modifying them. It checks all entry checksums, verifies that the selected slot went from occupied to empty and reports changes to the entry, load-screen profile and checksums. Offsets are absolute. Exit code 0 means all other bytes matched, 1 means the pair could not be verified and 2 means other bytes changed. Record the game build, DLC configuration and results separately for a multi-character roster and the last character. A matching comparison alone cannot establish that a slot can be loaded, reused or saved again.

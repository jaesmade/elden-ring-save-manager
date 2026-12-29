# ERSM navigation redesign

**Design proposal only** · [Open the interactive study](navigation-study.html)

Start with **A · Gilded sidebar**. Keep ERSM's dark green and gold, simplify the top bar, and give each character one editing workspace. A player working on a build should be able to move from a weapon to a talisman to a spell, see what changed and export once.

## Compare the three layouts

The study starts with one pending Grace. Search for **Gatefront**, select it, switch to **Spirit Ashes**, stage **Black Knife Tiche**, and choose **Review changes**. Switch between A, B and C while doing this. The sample draft stays in memory across layout changes. Use **Clear demo draft** in Review to try a different character. The menu, search, staging and review are simulated. File actions never read or write saves.

| Direction | Navigation and visual treatment | Best fit | Trade-off |
| --- | --- | --- | --- |
| **A · Gilded sidebar** | Charcoal green, antique gold, serif page headings. A labeled left rail groups tools by character, items and world. | Frequent trips between categories and room for Phase 4. | The rail takes about 200 pixels. Collapse it to a labeled **Tools** menu on smaller windows. |
| **B · Compact tabs** | Midnight blue, cool blue selection, smaller rows. A horizontal tab strip gives the table the entire window width. | Comparing inventory, equipment and spell columns. | Additional tabs compete for width. Use a keyboard-accessible **More** menu for overflow. |
| **C · Light explorer** | White and pale gray, deep green selection, lightly striped rows. The roster sits above the section list. | Checking the same information across several characters. | Ten slots can push tools off screen. Keep the two lists independently scrollable and the active slot visible. |

Choose one navigation model for production. Borrow B’s optional compact rows and C’s clear selection treatment in A. A later light theme can use the same layout. Maintaining three separate navigation systems would increase the testing required for each new editor.

## Top bar

Replace the current 80-unit banner with a standard Windows menu, about 36 logical pixels at normal text size. Leave the full application name in the native title bar. Keep game status visible at the far right in text, including the unknown state. **File**, **Settings** and **Help** are peers, each one opening its own dropdown.

| File | Settings | Help |
| --- | --- | --- |
| Open save… · Ctrl+O | Compact roster | Keyboard shortcuts |
| Refresh · F5 | Show playtime seconds, on by default | Editing safely |
| Characters | | About ERSM |

- Retain a prominent **Open save…** action on the empty screen. Keep **Migrate…** on the roster when applicable and preserve Ctrl+M. Keep delete, account replacement and direct Steam writes out of the menu.
- Use native access keys, arrow navigation, Enter and Escape. Apply the same foreground, background, checkmark and focus rules to menus, popups and dropdowns. Test the open popup as well as the closed control.
- Start with session-only display settings. Changing density or time formatting must never change saved playtime. The help panel should explain the distinction between exporting a copy and updating the selected Steam profile.

## A simpler path through ERSM

### 1. Choose a save and character

Keep the existing save chooser and ten-slot roster as the home screen. Show the save origin, account or local file, format, slot number, level and playtime. Keep the selected source visible during reload. Explain unavailable files, older saves, full rosters and view-only states where the player encounters them.

- Occupied slots get **Edit** and **More**. Put copy and character package export under **More**, with **Delete…** separated and labeled. The confirmation names the character and slot.
- Empty slots get **Create…** and **Copy here…**. Keep **Import character…**, **Swap slots…** and migration at roster level. Keep drag-to-swap and its keyboard alternative.
- Copy, swap, migration and replacement keep their source and destination comparison. Character creation keeps its own class, body, appearance, keepsake and final review steps.

### 2. Work on one character

Replace the source list with the tool rail while editing. The character bar always shows **‹ Characters**, name, slot, level, playtime and **Review changes (n)**. Keep save origin and format visible in the footer. Distinguish game state, checksum validity and eligibility to write to Steam. A valid checksum alone does not establish that writing is safe.

| Group | Page | What belongs there |
| --- | --- | --- |
| Character | Overview | Identity, held runes, lifetime totals and a short draft summary |
| Character | Attributes | Level target, point allocation and derived resources |
| Items & skills | Inventory | Carried items, storage, item search and quantities |
| Items & skills | Equipment | Weapons, armor, talismans, ammunition slots, upgrades, affinities and Ashes of War |
| Items & skills | Spells | Sorceries, incantations, memory slots and active spell |
| Items & skills | Spirit Ashes | Carried and stored copies, levels and legendary collection |
| World | Sites of Grace | Region and status filters, eligible sites, selection and restrictions |
| World, later | Map fragments and fog of war | Add each page when its editor is ready. Keep unfinished tools out of navigation. |

One click changes tools. Keep the current page’s query, region, selection and scroll position when leaving it. Keep incomplete numeric input visible when returning and block final review until validation passes. Avoid opening a second window just to move to another tool. Use a side panel for item details on wide windows and a full-page detail view with **Back to results** on narrow ones.

### 3. Review once

Every tool contributes to one draft bound to a single save hash and slot. Show the number of pending edits, with related effects grouped under the action that caused them. For example, equipping a talisman and its derived HP change should appear together. Identify every selected Grace in an expandable group. Use text labels for restrictions and changes as well as color.

- **Review changes** lists before and after values, links back to each page and explains dependent edits. Revalidate related changes on removal. If the remaining draft would be invalid, show what must change first.
- **Export new save…** remains the primary safe action. Show **Save to Steam** only for eligible Steam drafts, with explicit destination and replacement confirmation. Keep Grace changes export-only and preserve existing restrictions on both versions of Leyndell. Keep custom looks export-only in creation.
- When opening another save, changing slot, refreshing or closing with pending changes, offer **Review**, **Discard** or **Stay**. Never silently carry a draft to another character. If the source has changed, stop the write and offer a reload.
- Preserve account checks, game-process checks, Steam Cloud guidance, staged verification and existing write paths. No automatic saving or storage of draft data.

## Implementation sequence after design approval

| Step | Work | Completion check |
| --- | --- | --- |
| 1. Menu and roster | Change `MainWindow.xaml` and `Theme.xaml`. Wire the menu to existing commands. Simplify row actions without changing slot behavior. | Open, refresh, migrate, drag, swap, create, copy, import, export and delete previews remain reachable by mouse and keyboard. |
| 2. Character workspace | Separate the character editing path from `TransferWindow`. Host Overview and Attributes as WPF controls with one in-memory `CharacterEditPreview`. Keep other operations on their existing paths. | Moving between pages preserves text, validation, runes and stats. Switching characters never drops edits silently. |
| 3. Reusable tools | Move Inventory, Equipment, Spells, Spirit Ashes and Sites of Grace into the workspace incrementally. Reuse existing catalog styles, filters and validation. | Each page restores view state. A mixed gear, spell and Grace draft reviews together and remains export-only. |
| 4. Review and polish | Finish grouped review, keyboard navigation, focus restoration, density and accessible contrast. Retire redundant dialogs once behavior matches. | Compare the same generated drafts before and after the overhaul. Verify identical save results and unchanged restrictions. |

### Release checks

- Test at the current 830 × 530 minimum and 1100 × 788 default, plus 125% and 150% display scaling. Keep review and navigation reachable without horizontal window scrolling. Give long character names and file paths a way to reveal the full value.
- Check empty, full, duplicate-name and partially populated rosters using synthetic saves. Verify seconds, disabled reasons, changed-file handling and canceled actions.
- Complete a keyboard-only trip from **Open save** to **Sites of Grace** to **Review** and back. Confirm focus returns to the originating row. Check popup text on selected, hovered, disabled and focused entries.
- Run existing core and desktop tests, then add smoke checks for menu actions, mixed drafts, draft abandonment, search restoration and restricted export. Use disposable exports for in-game verification.

This is a design track alongside the gameplay roadmap. It leaves Phase 4 verification, map fragments and fog of war in their existing order.

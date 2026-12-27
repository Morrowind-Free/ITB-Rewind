# Changelog

[中文](CHANGELOG.md) · English

## 2.2.1

- Validate the destination and show its path before restoring. Require a fresh comparison if the approved files or verification status change.
- Keep rotated boards separate from newer profile and undo data. Flag these boards as unverified. Check companion files and handle compact tables and extreme numbers.
- Switch profiles in backup history, including profiles with only backups. Preserve current statistics when a legacy backup lacks them.
- Separate the force-quit action from the initial restore button. Preserve notes during run changes, report preference write failures and reduce repeated parsing of large histories.
- Preserve modified mod scripts during reinstall and target the selected macOS bundle. Add an isolated desktop regression test and package verification.

## 2.2.0

- Compare all three save files for duplicates. Replace tactical pruning with optional age limits and recoverable Trash.
- Add integrity status, before-and-after comparisons, explicit force quit confirmation, restore results and per-profile undo. Legacy records without full checksums are unverified.
- Group the timeline by battle and show the disk save and forks. Search by note, mission or date and filter by island and kept status.
- Add folder pickers, recording controls and recovery to Settings. Expose health and lineage in CLI JSON.

## 2.1.0 (release candidate)

- Keep an existing disk save from the window or `--capture`, check records with `--verify`, and stream JSON Lines with `--watch --json`.
- Capture the first save of a new profile and retry failed captures. Archived profiles remain browsable when saves are unavailable.
- Check files before restoring, back up original bytes and roll back failed replacements. Preserve custom files on uninstall.
- Show newest steps first, complete keyboard navigation and fix scaling, scrolling and preview focus. Windows game previews are opt-in.
- Test before packaging a release, check the version and include checksums for all six archives.
- Traditional Chinese is complete again: the 18 entries added after 2.0.0 carried Simplified Chinese only, so those places fell back to English in a Traditional Chinese window. They now have their own wording, and an entry that lacks one falls back to Simplified Chinese instead of jumping to English.
- The note field now uses the same font family as the rest of the window. It was pinned to `Segoe UI`, so a note typed in a Chinese window could show as boxes or in a different face.
- More CJK font candidates: Simplified, Traditional, Japanese and Korean each gained common families (`Noto Sans SC/TC/JP/KR`, `SimHei`, `SimSun`, `MingLiU`, `Meiryo`, `Droid Sans Fallback` and so on), so a system with only a few fonts installed still lands on one that has the glyphs.
- Text width is measured with the current language's culture and writing direction, the way it is drawn; Arabic no longer measures wider than it paints.
- The Lua entry on the game side writes English and Chinese on the same log line (`loaded, version 2.0.0 (已加载，版本 2.0.0)`), and its comments are in English like the rest of the repository.
- Chinese docs: `docs/` gained a Chinese copy of architecture, data format, platforms, development and FAQ (`.zh.md`), cross-linked with the English ones; the Chinese README now points at the Chinese pages.
- `CHANGELOG.en.md` added; the English README's Changelog link points at it.
- Two doc lines that no longer matched the code: `Paint()` is `Render()` / `PaintAll()`, and `manifest.lua`'s `label` is the v1 Chinese summary printed by `--list`, not the line shown in the window.
- The docs now state the encoding rule: text files are UTF-8 without a BOM.
- The window picture in the docs is the current build (light theme, Simplified Chinese) instead of the 1.2 window; the English README says the interface follows the game's settings.
- Settings gained a "Theme" row that switches the window between light and dark; picking one previews it, confirming writes `theme` into `window-ui.txt`. Light is the default, and an older file without the key counts as light.
- "Opacity" replaced the old "density" wording (`opacity`'s Chinese text, Traditional Chinese included), so it matches what the system calls it.
- The two palettes live in `Palette` inside `Skin.cs`; the window, the note field and the hover picture follow the switch, and button hover on light now darkens instead of washing out to white.
- Unit tests for `UiState`: theme default, read and write, older files, unknown values.
- Fixed `--game` silently ignored when it pointed at a folder that is not the game: it used to fall back to auto-detection and install the mod entry into another copy on the machine (`--uninstall` would remove that one). The folder is now checked first; when it is not recognised, `E_GAME_MISSING` and exit code 3, with no file written.
- The `--game` check sits in `GameService.Require`, so `--install`, `--uninstall`, `--paths`, `--list` and the rest all go through it.
- More unit tests: `InstallService` (install, already occupied, `--force` backup, uninstall and restore, mod loader detected), `SnapshotMarks` (marks for the same node and their parsing), `GameService.Require`. 30 became 56.
- `dotnet format` against `.editorconfig` fixed the `case` indentation in `SnapshotMarks.cs` and `Icons.cs`.
- CI gained two checks: `dotnet format --verify-no-changes`, and "`--game` pointing at an empty folder must return 3 and must not install".

## 2.0.0

Cross-platform rewrite. The old records, settings and log formats are unchanged; a v1 data folder carries straight over.

- **Cross-platform**: the window and the engine moved from WinForms + PowerShell to .NET 10 + Avalonia. Windows, macOS and Linux each get a self-contained single file that runs from the downloaded zip, with no .NET to install.
- **Portable packages**: `scripts/package.ps1` / `package.sh` build all six at once — `win-x64`, `win-arm64`, `osx-x64`, `osx-arm64`, `linux-x64`, `linux-arm64` — with `SHA256SUMS.txt`; a pushed tag publishes them from GitHub Actions.
- **Command line**: the same executable with arguments is the CLI (`--install`, `--uninstall`, `--list`, `--restore`, `--watch`, `--paths`, `--self-test`, `--version`), exit codes 0/1/2/3. Called from a terminal on Windows it waits and prints normally.
- **Save paths**: macOS uses `~/Library/Application Support/IntoTheBreach`, Linux uses `$XDG_DATA_HOME/IntoTheBreach`; the data folder follows the same rule. `REWIND_DATA_DIR`, `REWIND_SAVE_DIR` and `ITB_GAME_DIR` override them.
- **The mod entry is optional**: the window only needs save files, so going back works without it. When there is no `scripts` folder the installer says why and skips it; when ITB Mod Loader is present its own entry is left alone.
- **Engine rewrite**: save parsing, canonical hashing, deduplication, recycling old attempts, write-back backups and `last_profile` all moved into `Rewind.Core`, with no UI dependency and tests against fake saves.
- **Window redrawn**: same 464×664 design size and colours, now drawn with Avalonia; icons are built-in vectors instead of Segoe MDL2; the note box is an overlaid `TextBox`; position, text size and opacity are still remembered.
- **Tests**: the Pester scripts became xUnit, covering parsing, hashing, keeping/deduplicating/reviving, protect and expiry, write-back and backups, settings, pictures and the text table — 30 in total.
- **CI**: build and test on Ubuntu, Windows and macOS, each also producing one single-file package.
- **Repository tidy-up**: MIT licence, bilingual README, CONTRIBUTING, SECURITY, code of conduct, issue/PR templates, and `docs/` with architecture, data format, platforms, development and FAQ.
- **Removed**: `mod/app/*.ps1`, `src/app/*.cs`, `install.bat`, `launch.bat`, `build.bat` and the old Pester scripts.

Known limit: hover pictures are still captured only on Windows; macOS and Linux show the picture a row already has.

## 1.2.1

- Fixed the list collapsing to one row after enlarging the text: it used to scale the font but not the row height, so past 100% (or when a scaled game window made the window bigger) the second line, the time and the context header were pushed out. Layout, fonts and hit areas now all work from the 464×664 design size and are scaled when painting, with pointer coordinates converted back.
- Fixed the note field being invisible on the note page: the window is layered and does not paint child controls, so typing only showed in the IME popup. The note box became its own borderless small window (`NoteField.cs`), positioned from the design coordinates and following the window while dragging, scaling and fading; `Enter` saves, `Esc` cancels, `Alt+F4` closes only the field.
- Fixed a click on the main window covering the note field: the field is now an owned window of it.
- Fixed existing snapshots being hidden when the save folder was missing: the "game not found" page only appears when there is neither a profile nor a snapshot.
- The docs describe the new scaling and the note field.

## 1.2.0

- The window was redrawn: three background layers, rounded cards, hairline borders and one accent colour; corner ornaments, repeated separators and decorative accent bars are gone.
- Title and icon became a short name plus an icon font; the header turns into a back arrow and a page name on sub-pages, and settings only appear on the list page.
- Profile rows show only the profile name, with the switch arrows on either side; the status line appears only while the game runs, while reading or on error, and "N steps" is no longer repeated.
- The tabs became a segmented control with the name and the count centred as one unit; no count is shown when there is nothing to count.
- Rows were rearranged: first step on top, grid and protect below, the time right-aligned and making room by its real width; a group header appears only for the same position, otherwise one small line under the tabs explains it.
- Settings became two sliders (text 85–135%, density 40–100%) and two sections, appearance and data, with the version moved to the bottom.
- Confirm, note and error became centred pages of their own; only the destructive delete button is filled red, and a destructive action no longer lands on Cancel.
- The note page is an input card with an explanation and shows which step the note belongs to; the empty state puts the hint and Open game together.
- Keyboard: `←` `→` switch tabs, `1` `2` `3` jump straight to one, `Space` toggles protect; `Esc` cancels first on the settings page, then closes.
- The text table had its titles, confirmations, deletes, notes and empty states rewritten, and unused keys removed.
- The author, Morrowind_科学家@B站, is credited at the bottom of the settings page and in both READMEs.
- The window opens at the remembered position, and next to the game window when there is none.
- After going back, the status line says the game is open again at that point instead of wrongly reporting that the step is already listed, and no longer stays on "going back".
- After going back, This run still means the run that was just restored; when a battle is being played and nothing is on disk, `current-run.txt` remembers which run it is.
- With nothing on disk, Earlier run no longer lists the contents of This run a second time.
- In a short window, the version no longer overlaps the Data card.
- Writing a save back is a whole-file atomic replace, so the file is never briefly missing; `profile.lua.backup` belonging to a later position is cleared as part of it.
- The snapshot test script's data folder argument matches `LOCALAPPDATA`, so the smoke test no longer points at two different folders.
- Code, comments and docs were checked against the current implementation: unused entry points, fields and old data compatibility branches were removed.

## 1.1.0

- The window became fixed sections: title, profile, tabs, list and action bar each own a band. The window no longer moves or resizes as the list grows, a row is selected or a message appears.
- The list became two lines: the step on the first, grid, undo, pod and unit changes on the second. Switching content no longer squeezes the other text.
- Window transparency is composited by layer instead of colour-keying the background; rounded corners, borders and the selection marker no longer show hard edges.
- The picture appears about 0.14 s after the pointer rests on a row; the frame has a fixed size and does not flicker when moving between rows.
- Going back asks first; it says so plainly when a battle is in progress and nothing is on disk.
- Added "release" next to "keep". Keeping and a note both stop automatic clean-up.
- The three top tabs are always visible and carry counts; "duplicates" was renamed "old attempts", which says what it means.
- The list supports the arrow keys, Home, End, Enter and Delete; buttons and rows have a hand cursor.
- Settings gained Open log, Open folder and the version number.
- The progress on disk is backed up before writing back; the reset buffer and old backups belonging to a later position are cleared at the same time; the file is written to a temporary name and then replaced.
- The snapshot store was split into modules under `mod/app/lib/`; the window was split into files under `src/app/`.
- One log format, with sources `lua`, `window`, `save`, `watch` and `install`; exceptions are written with the full stack.
- A position that could not be read is still kept, and its whole content takes part in the comparison instead of the step being dropped because it could not be canonicalised.
- The install and launch scripts build the window when they need to; build output stays out of the repository.
- The docs were rewritten for the current folders, nodes, log and tests; development notes and a test suite were added.

## 1.0.0

- First release: a snapshot is kept on save-and-quit, the window lists the steps to return to, and the step is written back and the game reopened after confirmation.
- One row per position; older attempts that are worse in every respect wait for clean-up; the progress on disk is backed up before writing back.

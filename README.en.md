# Rewind · Into the Breach

[Download 2.2.1](https://github.com/Morrowind-Free/ITB-Rewind/releases/tag/v2.2.1) · [中文](README.md) · [Changelog](CHANGELOG.en.md) · [Platform notes](docs/platforms.md)

Rewind is an offline save manager for *Into the Breach*. It records progress as the game saves to disk. Browse battles on a timeline and compare island, turn, grid power and mech health before restoring a step.

Returning does not call the game's Reset Turn, so it costs no resets and does not trigger Temporal Reset or the pilots' lines about it.

![The window](docs/rewind-2.2-light.png)

The interface follows the game language. The example shows sample saves in Simplified Chinese. See the [dark theme](docs/rewind-2.2-dark.png) and [restore comparison](docs/rewind-2.2-compare.png).

- Cross-platform: one portable single file for Windows, macOS and Linux. No .NET install, no other runtime.
- Reads older records. Older versions ignore new trash markers. Use a single version per data folder.
- No network access, no changes to the game executable, writes to a save only when you ask.

Version **2.2.1** uses the save format checked against game build 1.2.93. By Morrowind_科学家.

## Download

Download and extract the ZIP for your system. Run `rewind` (`rewind.exe` on Windows). Save and quit the game before your first restore.

| System | Package |
|---|---|
| Windows x64 | [rewind-2.2.1-win-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-win-x64.zip) |
| Windows ARM64 | [rewind-2.2.1-win-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-win-arm64.zip) |
| macOS Apple Silicon | [rewind-2.2.1-osx-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-osx-arm64.zip) |
| macOS Intel | [rewind-2.2.1-osx-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-osx-x64.zip) |
| Linux x64 | [rewind-2.2.1-linux-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-linux-x64.zip) |
| Linux ARM64 | [rewind-2.2.1-linux-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-linux-arm64.zip) |

Portable builds are unsigned. Verify the source and check your archive against [SHA256SUMS.txt](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/SHA256SUMS.txt).

## Build from source

You need the [.NET SDK 10](https://dotnet.microsoft.com/download). Build and test:

```bash
dotnet build Rewind.slnx
dotnet test tests/Rewind.Core.Tests/Rewind.Core.Tests.csproj
```

Publish for your platform:

```bash
dotnet publish src/Rewind.Desktop/Rewind.Desktop.csproj -c Release -r win-x64 --self-contained true -o out
```

Replace `win-x64` with `osx-arm64`, `linux-x64` and so on. To build all six at once:

```bash
bash scripts/package.sh          # macOS / Linux
pwsh scripts/package.ps1         # Windows
```

The packages and `SHA256SUMS.txt` land in `artifacts/`.

## Using it

1. Select a profile. If detection fails, choose the game folder and the folder containing `profile_*` in Settings. Folder choices take effect immediately.
2. Save and quit in the game. Automatic recording starts with the next disk change. Use **Keep disk save** for existing saves. A manual capture keeps the matching step if the main save, profile and undo files all match.
3. Expand a battle in **This run** or **Earlier runs**. The disk save identifies the current run. New progress after returning to an earlier point can create a branch. **Details** shows the parent, full note, integrity status and folder.
4. Compare the island, turn, grid, mech HP and available preview. Save and quit first to preserve unsaved moves. Windows requests a normal exit first. Force quit requires separate confirmation. Check the result for profile selection and launch status.
5. Click **Undo restore** on the result page or select one of the last five backups per profile under **Settings → Restore backups**. Restoring a backup also backs up the current files.

### Before restoring

Check the destination profile folder on the comparison screen. If the game saves again or the target files or verification status change, compare again. Select an existing game save folder. Rewind rejects its own snapshot and backup folders as destinations.

A rotated `saveData.lua.old` only identifies the previous board. Version 2.2.1 labels these steps unverified. Restoring one preserves the current profile and clears the undo buffer. If only backups remain, use the arrows in **Settings → Restore backups** to select the profile.

### Finding and keeping steps

- Click the magnifier or press `Ctrl+F` to search notes, missions and local dates (`YYYY-MM-DD`). Combine this with island and kept-step filters. Click a battle heading to fold the group.
- Automatic recording can be paused. Automatic steps stay indefinitely by default. Choose 30 or 90 days to move older ones to Trash. Manual, noted and pinned steps stay. Tactical stats have no effect on retention.
- **Details → Delete** moves a step and its preview to Trash. Recover it or delete it permanently there. Legacy old attempts are also available in Trash.
- Damaged steps remain visible and cannot be restored. Review unverified records before proceeding. These include unknown formats and older records without a complete checksum.
- Windows can capture the foreground game window when previews are enabled in Settings. This is off by default. Pictures stay local. Hover to view existing pictures on any platform.
- Use the arrow keys to navigate, Home and End to jump, N to edit a note, Space to pin, Enter or Delete for confirmation and Esc to go back. Keys 1–3 switch tabs.

## Command line

The same executable, with arguments, is a command line tool:

```text
rewind                      open the window
rewind --install            copy the mod entry into the game folder
rewind --uninstall          take it out again
rewind --capture            keep the current save on disk
rewind --verify             check for incomplete or changed steps
rewind --list [--all]       print kept steps (--json for scripts)
rewind --restore <id>       put a step back (the game must be closed)
rewind --watch              follow the save folder
rewind --paths              print the folders in use
rewind --self-test          check the bundled texts
rewind --version
```

Options: `--game <dir>`, `--save-dir <dir>`, `--data-dir <dir>`, `--profile <name>`, `--force`, `--seconds <n>`.

Use `--list --all` to include Trash. Unverified restores require `--force`. Damaged or trashed steps cannot be restored.

For multiple saves, use the folder name, e.g. `rewind --capture --profile profile_AI`. `--verify --json` reports the count and issues, returns `1` on problems and leaves the steps intact. `--watch --json` emits one JSON object per line. Close other writers using the same data folder before running `--capture`, `--watch` or `--restore`.

Exit codes: `0` done, `1` error, `2` the game is running, `3` the game or the step was not found.

## Mod entry and platform limits

The window only reads and writes save files; **it works without the mod installed**. The entry exists so that log lines from inside the game and the version number end up in the same log:

- On Windows with [ITB Mod Loader](https://github.com/itb-community/ITB-ModLoader), Rewind shows up under Mod Content. Without the loader, the installer only writes `scripts/modloader.lua` when it is empty; anything else is left alone.
- The loader is Windows-only. On macOS and Linux there is no `scripts` folder to write to, so the installer explains this and skips it; going back still works.

Reinstallation stops if existing Rewind scripts differ from the bundled files. `--install --force` applies only to the loader entry, which is backed up first. Use Settings to change the game location.

## Where the files are

| Purpose | Windows | macOS | Linux |
|---|---|---|---|
| Saves | `%USERPROFILE%\Documents\My Games\Into the Breach` | `~/Library/Application Support/IntoTheBreach` | `$XDG_DATA_HOME/IntoTheBreach` or `~/.local/share/IntoTheBreach` |
| Records and log | `%LOCALAPPDATA%\ITB-Rewind` | `~/Library/Application Support/ITB-Rewind` | `$XDG_DATA_HOME/ITB-Rewind` or `~/.local/share/ITB-Rewind` |
| Mod entry | `<game>\mods\rewind\` | same, when the game has `scripts` | same, when the game has `scripts` |

Overrides: `REWIND_DATA_DIR`, `REWIND_SAVE_DIR`, `ITB_GAME_DIR`.

The data folder holds `log.txt` (game, window and scripts share it; over 512 KB only the later half is kept), `snapshots\`, `restore-backups\` (at most five per profile), `screen-cache\` and `window-ui.txt`.

## Limits

During a battle the game does not leave that battle on disk, so every action is not captured automatically. A battle that is still being played and has not been saved and quit will not be there when you go back. To keep the step before the grid fails, save and quit first.

The board and turn come from the saved step. Profile statistics are restored only if the snapshot includes them. Future random events may differ.

Find backups under `restore-backups/<profile>/<time>/`. Use the in-app recovery flow. Keep a separate copy of any damaged files during troubleshooting.

## Layout

```text
src/Rewind.Core/       snapshot engine, save parsing, install and restore (no UI, unit tested)
src/Rewind.Desktop/    Avalonia window and the command line, built into one rewind file
mod/scripts/init.lua   Lua entry on the game side (embedded in the binary)
mod/game/log.lua       game-side logging
tests/Rewind.Core.Tests/
tests/Rewind.Desktop.Smoke/
docs/                  architecture, data format, platforms, development, FAQ
scripts/               packaging
```

More detail in [docs/architecture.md](docs/architecture.md) and [docs/data-format.md](docs/data-format.md); development, platforms and the FAQ live under [docs/](docs/), each page in English and in Chinese (`.zh.md`).

## Troubleshooting

- **The window does not open**: run `rewind --self-test` and `rewind --paths`; the log is `log.txt` in the data folder.
- If the game is missing, choose the game folder in Settings or set `ITB_GAME_DIR`.
- **The mod is not listed in the game**: check that the folder is `<game>\mods\rewind\`; with ITB Mod Loader, enable it under Mod Content.
- **The list is empty**: in the game press Esc and choose Save & Quit. Pausing mid-battle keeps nothing.
- **Want the reason**: Settings → Open log.

## Licence

MIT, see [LICENSE](LICENSE). *Into the Breach* and its assets belong to Subset Games; this project ships no game files.


# Platforms

[中文](platforms.zh.md) · English

Rewind is one code base for the desktop systems the game ships on. The window only needs save files, so every platform gets the same features except where a feature depends on the operating system.

| | Windows | macOS | Linux |
|---|---|---|---|
| Window, list, restore | yes | yes | yes |
| Save folder | `%USERPROFILE%\Documents\My Games\Into the Breach` | `~/Library/Application Support/IntoTheBreach` | `$XDG_DATA_HOME/IntoTheBreach` or `~/.local/share/IntoTheBreach` |
| Records | `%LOCALAPPDATA%\ITB-Rewind` | `~/Library/Application Support/ITB-Rewind` | `$XDG_DATA_HOME/ITB-Rewind` or `~/.local/share/ITB-Rewind` |
| Mod entry (`mods/rewind`) | yes | only if the game has `scripts` | only if the game has `scripts` |
| ITB Mod Loader | yes | no (loader is Windows-only) | no |
| Hover picture capture | opt-in, foreground game client only | shows existing pictures only | shows existing pictures only |
| Window size follows the game window | yes | screen size | screen size |

## Why the mod entry is optional

The game keeps `saveData.lua`, `profile.lua` and `undoSave.lua` in the save folder. Rewind reads those files, copies them into its own data folder, and writes them back when asked. None of that involves the game process.

The Lua entry under `mods/rewind` exists for two smaller things: it appends the game's own log lines to `log.txt`, and it reports the version the game loaded. When the entry cannot be installed (no `scripts` folder, or another `modloader.lua` with different content), the window says so once and everything else keeps working.

## Paths the installer looks at

The installer finds a copy of the game by, in order:

1. `--game` on the command line;
2. `ITB_GAME_DIR`;
3. the recorded game folder (written by an earlier install or start);
4. the running game process;
5. Steam library folders and the uninstall registry (Windows), `/Applications` (macOS);
6. well-known GOG and Steam paths.

On macOS a bundle is accepted, and the `scripts` folder is looked up under `Contents/Resources` and `Contents/Resources/Data/StreamingAssets`.

## Data overrides

- `REWIND_DATA_DIR` — records, log, backups.
- `REWIND_SAVE_DIR` — the game's save folder.
- `ITB_GAME_DIR` — the game folder, also used by `--install` and the Open game button.

These are read by both the window and the command line, which makes portable and test setups possible.

## Chinese text

The interface follows the language in the game's settings, and both Simplified and Traditional Chinese are in the text table. Fonts are picked per language: Simplified tries `Microsoft YaHei UI`, `PingFang SC`, `Noto Sans CJK SC` and then other CJK faces the system has; Traditional tries `Microsoft JhengHei UI`, `PingFang TC`, `Noto Sans CJK TC` and so on. The note field uses the same family, so Chinese typed into it is shown in a face that has the glyphs.

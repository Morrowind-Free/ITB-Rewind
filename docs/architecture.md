# Architecture

[中文](architecture.zh.md) · English

Rewind is two projects and a small piece of Lua.

```text
┌──────────────────────────── rewind (one executable) ───────────────────────────┐
│  Rewind.Desktop                                                                │
│    Program.cs      arguments: window or command line                           │
│    MainWindow.cs   Avalonia window, note text box, hover picture, sync loop     │
│    RewindSurface   the drawn UI: layout, painting, hit testing, pages           │
│    Cli.cs          --install/--list/--restore/--watch/--paths/...               │
│  ──────────────────────────────────────────────────────────────────────────    │
│  Rewind.Core                                                                   │
│    AppSession      one place for the list, the settings and the background work │
│    SnapshotStore   capture, dedupe, retention, screen, listing                  │
│    SaveNode        save file -> island/region/turn/team/hp/...                  │
│    SnapshotMarks   why two rows for the same battle differ                      │
│    RestoreService  backup, atomic write back, stale file cleanup                │
│    InstallService  mods/rewind + modloader.lua entry                            │
│    GameService     find/start/stop the game                                     │
│    Paths, Log, Strings, UiState, PawnNames                                      │
└────────────────────────────────────────────────────────────────────────────────┘
             │ writes                       │ reads
             ▼                              ▼
   data folder (records, log)        save folder (saveData.lua, ...)
```

## Why the core is separate

`Rewind.Core` has no UI dependency. It can be tested against fake save folders, and a future console or web front end can reuse it. The window never parses a save file itself.

## Capturing a step

1. The game writes `saveData.lua` when the player saves and quits (or when a battle ends).
2. A `FileSystemWatcher` in `TransientSaveWatcher` notices `saveData.lua.old`, which the game writes while rotating saves; this covers the short-lived moments before the file settles.
3. `AppSession.Sync` compares file signatures (`size + last write`) on a timer, waits until the file size stops changing, then calls `SnapshotStore.Capture`.
4. `SaveInspection` checks delimiters, strings and top-level tables without executing Lua. `Capture` rejects damaged saves and compares both canonical and raw file digests. It rechecks after copying. An identical manual capture updates the origin.
5. Primary captures and restores update the profile's `.head` file. The next capture links to a parent in the same profile and run. `Timeline` labels siblings by time and ID at actual forks. Entries without a parent have no branch label.
6. Retention is unlimited by default. Optional 30 or 90 day limits move eligible automatic steps to Trash. The latest, current, manual, noted and pinned steps stay. Only an explicit permanent delete removes a trashed step.

## Restoring a step

`RestoreService.Restore`:

1. Validate the folder, profile, required files and available checksums. The window checks before stopping the game. Restore requires the game to be closed.
2. Stage files beside their destinations and back up the original profile and stale buffers under `restore-backups/<profile>/<stamp>/`. Keep the last five copies per profile.
3. Replace files individually, removing obsolete undo buffers. A failure triggers rollback in reverse order. A sudden process exit may still require manual recovery from a backup.
4. The window separately updates `last_profile` in `settings.lua` and its existing backup. CLI restore only writes the profile.

The window probes write access first. Windows requests a normal exit. Force quit requires separate confirmation bound to the same process and start time. Rewind waits for stable profile files. Undo validates the profile and `rewind.sha256`, then uses the same staging, backup and rollback path. The result reports profile selection and launch separately.

The window records the displayed disk and source digests and verification status. Preflight and restore read and compare the bytes again. A new save on exit invalidates the earlier approval. A rotated `saveData.lua.old` is stored without borrowing the current profile or undo data. The profile list includes backup-only profiles.

## The window

`MainWindow` is a borderless, transparent Avalonia window. Everything inside is drawn by `RewindSurface`, which keeps a design canvas of 464×664 and scales it. Layout produces a list of hot spots (boxes with ids); painting draws them; pointer and keyboard events hit-test against the same list. Notes and search share an Avalonia `TextBox` overlaid on the canvas.

Colours come from `Skin`, which holds two `Palette` instances (light and dark) and the one in use. Switching the palette repaints the canvas and re-brushes the note field; nothing else in the window is theme-aware, and light is the default.

A background loop calls `AppSession.Sync` roughly once a second and applies the resulting `WorldState` on the UI thread, so a slow folder never freezes the window. The window itself ticks at ~8 Hz for animations, opacity, and the note box position.

## Logging

One `log.txt` in the data folder receives lines from the window (`window`), the engine (`save`, `install`, `session`), and, when the Lua entry is installed, the game (`lua`). Lines are `yyyy-MM-dd HH:mm:ss LEVEL source message`; identical consecutive lines are folded; the file is cut to 256 KB when it passes 512 KB. The file is UTF-8 without a BOM, so Chinese written by the window and by the Lua entry needs no code page on the reading side.

## Threading rules

- `AppSession` serialises `Sync`, `Restore`, `SetNote` and friends behind one lock.
- File work happens off the UI thread.
- The window only touches its own state on the UI thread; `Apply(WorldState)` is the hand-over point.

## What is deliberately absent

- No network access, no update check, no telemetry.
- No game process memory reading or writing.
- No game file modification beyond `mods/rewind` and the optional `scripts/modloader.lua` entry.

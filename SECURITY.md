# Security

Rewind runs locally and talks to nothing. It has no network code, no update checker, no telemetry, and no background service.

## What it touches

- The save folder of the game: reads `saveData.lua`, `profile.lua`, `undoSave.lua`, `settings.lua`; writes a profile's save files, and `last_profile` in `settings.lua` / `settings.lua.backup`, only when you ask it to restore or when it remembers the profile.
- Its own data folder: snapshots, backups, optional foreground game previews on Windows (off by default), the log and `window-ui.txt`.
- The game folder includes `mods/rewind/` and the optional `scripts/modloader.lua` entry. An explicit `--force` saves the previous entry to `modloader.lua.rewind-backup` before replacement. Reinstalling stops if existing Rewind scripts differ from the bundled versions, even with `--force`.

Rewind detects the game by process name and checks the executable path before requesting an exit. Force quit needs a separate confirmation for the same process and start time. Rewind does not read game memory or upload files.

Snapshot and backup hashes detect accidental changes. They do not authenticate the source. Only restore saves you trust. Review unverified records first. A damaged record cannot be restored through the window or CLI. Trash keeps the original files until permanent deletion. Backup rotation keeps the five most recent managed backups per profile.

The window checks the current save, selected record and verification status again before restoring. Changes require another comparison. See [the file list](docs/data-format.md#settings-written-back-to-the-game) for buffers cleared on restore.

The selected save and game folders are stored in `save-root.txt` and `game-root.txt`. Step notes, paths, game previews and logs can contain personal information. Review them before sharing a report.

## Reports

If you believe you have found a problem that can make Rewind write somewhere it should not, or run code from an untrusted file, please report it privately through the repository's security advisory page rather than a public issue.

Include the version (`rewind --version`), the operating system, and the smallest set of steps that shows the problem. Please do not attach a real save you would rather keep private; a fabricated one is usually enough.

There is no bounty programme. Reports are answered as time allows, and fixed issues are named in the changelog once a release is out.

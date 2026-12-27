rewind 2.2.1 — Into the Breach step-back tool
==============================================

This folder is self-contained. Run "rewind" (Windows: rewind.exe). Nothing else
needs to be installed: the .NET runtime is inside the file.

The window keeps and restores steps. The command line does the same things:

    rewind --paths            show the folders in use
    rewind --install          copy the mod entry into the game folder
    rewind --capture          keep a save already on disk
    rewind --verify           check steps for missing or changed files
    rewind --list             print kept steps
    rewind --restore <id>     put a step back (the game must be closed)
    rewind --help             everything else

Where things are
  saves     Documents\My Games\Into the Breach        (Windows)
            ~/Library/Application Support/IntoTheBreach  (macOS)
            ~/.local/share/IntoTheBreach                (Linux)
  records   %LOCALAPPDATA%\ITB-Rewind                 (Windows)
            ~/Library/Application Support/ITB-Rewind   (macOS)
            ~/.local/share/ITB-Rewind                  (Linux)
  log       log.txt inside the records folder

On macOS, check the archive checksum and follow your Mac's security prompts.
The portable builds are unsigned.

Close Rewind before using --watch, --capture or --restore. With multiple saves,
choose one using --capture --profile profile_NAME. In the window, Windows game
previews can be enabled in Settings. They are off by default.

Ctrl+F searches notes, missions and local dates (YYYY-MM-DD). Click a battle
heading to fold it. Settings lets you select the game and save folders.
Choose an existing game save folder. Rewind rejects its own records and
backup folders as restore destinations. If files change during confirmation,
compare the saves again. Old boards recovered from saveData.lua.old are
unverified. Restoring one preserves the current profile and clears undo data.
An optional mod install keeps modified scripts even with --force.

Automatic recording starts with the next disk change. It is on by default.
Automatic steps stay indefinitely unless you choose 30 or 90 days. Expired
steps go to Trash. Manual, noted and pinned steps are kept. Only Delete
forever in Trash erases a step and its preview.

Save and quit first to keep unsaved moves. Compare the current and target
saves before restoring. Windows requests a normal exit first. Other platforms
may require a manual exit. Force quit requires a separate confirmation.
The result page offers Undo restore. Settings > Restore backups lists the
latest five backups per profile. Missing checksums or damaged files block
restore, even with --force. Review unverified saves before continuing.
CLI restore requires --force for these.

Licence: MIT. Into the Breach belongs to Subset Games; no game files are
included here.

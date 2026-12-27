# FAQ

[中文](faq.zh.md) · English

**Does it work without the mod installed?**
Yes. The window only reads and writes save files. The Lua entry adds log lines from inside the game and a version check; nothing else depends on it.

**Do I need .NET installed?**
No. The downloadable packages are self-contained single files. Only building from source needs the SDK.

**The list is empty.**
Check your profile and save folder. Automatic recording starts with the next disk change. Capture the current save manually to keep an existing file. For unsaved progress, press Esc in the game and choose Save & Quit.

**Can I keep a step in the middle of a battle?**
Only through the game's own save. Rewind does not call the game's save function and does not read process memory.

**Will going back give the same drops and reinforcements?**
Restoring a save brings back the saved board, turn and grid. The game determines subsequent random events, so identical outcomes are not guaranteed.

**Why is a step unverified?**
Older steps may lack complete checksums. A rotated `saveData.lua.old` also contains only a board. Restoring that board keeps current profile statistics and clears undo data. Prefer a complete record of the same turn when available.

**Why am I asked to compare again?**
The game may have saved on exit or the selected record may have changed. Save and quit first, then check the destination, current turn and selected record again.

**Is the reset counter consumed?**
No. Rewind does not call Reset Turn, so Temporal Reset and its pilot lines do not appear.

**Where are my records?**
Windows `%LOCALAPPDATA%\ITB-Rewind`, macOS `~/Library/Application Support/ITB-Rewind`, Linux `$XDG_DATA_HOME/ITB-Rewind` (or `~/.local/share`). `rewind --paths` prints the exact folders.

**What happens to the progress I had?**
Click Undo restore on the result page, or open Settings → Restore backups and select a time. Restoring a backup creates a new backup first.

Before writing, the current `saveData.lua`, `profile.lua` and `undoSave.lua` are copied to `restore-backups/<profile>/<time>/`. The last five backups per profile are kept even if a matching board exists. Profile statistics and undo data may differ.

**Why does the window say it cannot find the game?**
Choose the game folder under Settings or set `ITB_GAME_DIR`.

**The mod does not show up under Mod Content.**
Check `<game>\mods\rewind\scripts\init.lua` exists. The Mod Loader is Windows-only; on macOS and Linux there is nothing to enable and nothing is missing.

**macOS refuses to open the file.**
The portable build is unsigned. Check its source and checksum before following system prompts.

**Can I move the data folder?**
Set `REWIND_DATA_DIR`. Close the app before copying the whole folder. Older versions ignore new trash markers.

**Can two copies run at once?**
Only one window per data folder. Starting a second one brings the first to the front.

**Chinese text shows as boxes or question marks.**
The window picks a Chinese font for the game's language (see [Platforms](platforms.md#chinese-text)). Boxes mean the system has no CJK font at all; install one (Source Han Sans, Noto Sans CJK) and it clears up. Chinese in `log.txt` is always UTF-8 and opens correctly in Notepad or VS Code.

**Something looks wrong in a row.**
Settings → Open log. The log holds window, engine and (when installed) game lines in one file. Attach it to a bug report with the game build number.

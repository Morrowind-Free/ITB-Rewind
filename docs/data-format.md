# Data format

[中文](data-format.zh.md) · English

Everything Rewind writes is plain text plus PNG, in a folder of its own. The format is shared with v1 on purpose: an older build can open a newer data folder and the other way round.

## Data folder

```text
ITB-Rewind/
  log.txt
  window-ui.txt
  game-root.txt
  save-root.txt
  profile_AI.head
  snapshots/
    profile_AI/
      20261206-214512/
        saveData.lua
        profile.lua
        undoSave.lua        (when the game had one)
        manifest.lua
        screen.png          (when a picture was available)
  restore-backups/
    profile_AI/
      20261206-215003/
        saveData.lua
        profile.lua
        undoSave.lua
        rewind.sha256
  screen-cache/
    profile_AI.png
  incoming/                 (rotated saves, truncated files kept as .incomplete)
```

Snapshot folder names are the local time of capture (`yyyyMMdd-HHmmss`, with `-1`, `-2` on collision) under the profile folder. The row id shown in the list is `profile_AI/20261206-214512`.

## manifest.lua

A Lua table with a fixed field order. Readers use the order of keys only as a convention; all access is by name. Values are Lua strings, integers or booleans.

| Field | Meaning |
|---|---|
| `game_version` | Game build seen when the row was kept (`1.2.93` at the time of writing) |
| `profile` | `profile_...` folder name |
| `kind` | `turn_start`, `after_action`, `end_turn`, `deploy`, `mission_done`, `battle`, `shop`, `island_map`, `region_select`, `island_select`, `manual` |
| `run` | Run seed, as text |
| `island` | Island index, `-1` before an island is chosen |
| `region` | Region index |
| `mission` | Mission id, e.g. `Mission7` |
| `turn` | Turn number |
| `team` | Whose turn it is |
| `actions` | Actions already spent this turn |
| `network` / `network_max` | Grid power |
| `damage` | Damage taken this battle |
| `mech_hp` / `enemy_hp` | Sum of mech and enemy health |
| `slot` | Save slot, when known |
| `content_hash` | SHA-256 of the canonical save, uppercase hex |
| `group` | `keep` or `recycle` |
| `files_hash` | Digest of the three files. Missing values are unverified |
| `origin` | `manual`, `auto` or `rotation` for a rotated board. Missing legacy values are retained |
| `parent_id` | Optional parent ID within this run |
| `recycle_reason` | `age` for expired automatic records, `worse` in older records |
| `recycle_after` | Legacy field ignored for deletion |
| `protect` | `true` when the row was protected by hand |
| `label` | The one-line summary written at capture, in v1's Chinese wording; printed by `rewind --list`. The window builds its own line from the fields above, in the game's language. |
| `note` | Up to 200 characters |
| `captured_at` | Local time, `yyyy-MM-ddTHH:mm:ss` |

Example:

```lua
manifest = {
  ["game_version"] = "1.2.93",
  ["profile"] = "profile_AI",
  ["kind"] = "turn_start",
  ["run"] = "100",
  ["island"] = 0,
  ["region"] = 3,
  ["mission"] = "Mission7",
  ["turn"] = 3,
  ["team"] = 1,
  ["actions"] = 0,
  ["network"] = 5,
  ["network_max"] = 7,
  ["damage"] = 0,
  ["mech_hp"] = 3,
  ["enemy_hp"] = 4,
  ["slot"] = "",
  ["content_hash"] = "8B1F...",
  ["group"] = "keep",
  ["recycle_reason"] = "",
  ["recycle_after"] = "",
  ["protect"] = false,
  ["label"] = "第 1 岛 · Accord Repository · 第 3 回合开始 · 电网 5/7",
  ["note"] = "",
  ["captured_at"] = "2026-12-06T21:45:12",
}
```

`note` and `protect` are edited in place by rewriting just those lines, so unrelated lines and formatting survive a hand edit.

## Canonical save and content_hash

The hash is taken over a canonical rendering of `saveData.lua`, not over the raw bytes:

- tables are written with keys sorted;
- `time` fields are set to zero;
- `LiveEnvironment` and `Spawner` tables are dropped;
- `last_location` is dropped;
- numbers keep their source form.

The canonical hash preserves compatibility. Since 2.2.0, merging also requires matching raw file digests.

If canonicalization fails, hash the original text. Since 2.1.0, an optional `files_hash` follows the existing fields. For `saveData.lua`, `profile.lua` and `undoSave.lua` in order, append byte 1 and the raw SHA-256 digest of each present file, or byte 0 for a missing file. Store the SHA-256 of this sequence as uppercase hex. Older records use the checksums they have.

Manual deletion adds a `.rewind-trash` marker so even damaged manifests can be recovered. Age-based moves set `group = "recycle"`. The `profile_AI.head` file stores the timeline position. Each new backup's `rewind.sha256` covers all eight files including stale buffers. Recording defaults to `auto=on`. Retention accepts 0 (unlimited), 30 or 90 days.

## window-ui.txt

```text
x=1366
y=134
rx=1.0
ry=1.0
alpha=92
font=100
auto=on
retention=0
screenshots=off
theme=light
```

`x` and `y` store the window position. `alpha` and `font` store opacity and scale in percent. `screenshots` controls Windows game previews and defaults to `off`. `theme` is `light` by default or `dark`.

## Settings written back to the game

The window updates `last_profile` in `settings.lua` and its existing `settings.lua.backup` when remembering a profile. CLI restore writes only the selected profile.

Before a restore, Rewind backs up the existing `saveData.lua`, `profile.lua`, `undoSave.lua` and five buffers (`undoSave.lua.backup`, `undoLastSave.lua`, `saveData.lua.backup`, `saveData.lua.old`, `profile.lua.backup`). Restoring a snapshot clears those five buffers to avoid stale data. Missing `profile.lua` preserves the current statistics. Missing `undoSave.lua` clears the current undo data. Restoring a backup reinstates the buffers present in that backup.

## Log

`log.txt` lines:

```text
2026-12-06 21:45:12 INFO  save     Kept: ...\snapshots\profile_AI\20261206-214512
2026-12-06 21:45:30 INFO  lua      loaded, version 2.0.0 (已加载，版本 2.0.0)
```

Sources: `window`, `save`, `install`, `session`, `lua` (the entry inside the game), `cli`. Consecutive identical lines are counted instead of repeated. Above 512 KB the file is cut to its later 256 KB. The file is UTF-8 without a BOM; Chinese is written as is. The Lua entry puts English and Chinese on the same line, so one line reads the same for both audiences.

## Compatibility rules

- Do not rename or reorder existing manifest fields; add new ones at the end and make readers tolerate their absence.
- Keep the hash algorithm and canonical form stable, or rows that were deduplicated before will start appearing twice.
- `screen.png` is optional everywhere; a missing picture is never an error.

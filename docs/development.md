# Development

[中文](development.zh.md) · English

## What you need

- .NET SDK 10 (`dotnet --version` should print `10.x`).
- A text editor or an IDE that understands C# and XAML-free Avalonia projects (Rider, Visual Studio, VS Code with C# Dev Kit).
- The game is not needed for building or testing.

The repository pins the SDK band in `global.json` (`10.0.100`, latest feature band) and the package versions in `Directory.Packages.props`.

## Build and test

```bash
dotnet build Rewind.slnx
dotnet test tests/Rewind.Core.Tests/Rewind.Core.Tests.csproj
```

Tests use temporary folders and fake saves; they never touch a real save or start the game. They cover:

- save parsing for every step kind and the composed label;
- canonical hashing (order, `time`, `last_location`, environment tables);
- capture, duplicate detection, branching, trash recovery, retention and undo;
- restore, backups, stale undo and incomplete snapshots;
- settings (`last_profile`), profile display names;
- picture attachment, fresh versus stale;
- the bundled text table: all 16 languages, the three that every entry must carry, and the Traditional Chinese fallback.

On a Windows desktop, run `dotnet run --project tests/Rewind.Desktop.Smoke -c Release` to exercise stale confirmations, restore, undo, trash, search and settings. It uses disposable profiles and simulated process operations. The portable CLI smoke test still detects real game processes.

## Run

```bash
dotnet run --project src/Rewind.Desktop
```

The window reads the real save folder and writes to the real data folder. To experiment safely, point both elsewhere:

```bash
REWIND_DATA_DIR=/tmp/rewind-data REWIND_SAVE_DIR=/tmp/rewind-saves dotnet run --project src/Rewind.Desktop
```

Environment variables work the same on Windows (`$env:REWIND_DATA_DIR = 'D:\tmp\rewind-data'`).

The command line can be exercised the same way:

```bash
dotnet run --project src/Rewind.Desktop -- --paths
dotnet run --project src/Rewind.Desktop -- --list --json
```

## Project layout

| Path | Contents |
|---|---|
| `src/Rewind.Core` | Engine: save parsing, snapshots, restore, install, logging, strings. No UI types. |
| `src/Rewind.Desktop` | `Program`, `App`, `MainWindow`, `RewindSurface` (layout/paint/input), `Cli`. |
| `mod/scripts/init.lua` | Lua entry, embedded into the binary as `mod/scripts/init.lua`. |
| `mod/game/log.lua` | Game-side logger, embedded as `mod/game/log.lua`. |
| `tests/Rewind.Core.Tests` | xUnit tests and the fake-save fixture. |
| `tests/Rewind.Desktop.Smoke` | Offscreen desktop regression test on Windows. |
| `scripts` | Packaging, executable smoke tests and archive checks. |
| `docs` | Architecture, data format, platforms, FAQ. |

## Changing the window

`RewindSurface` is a single control that draws everything on a 464×664 design canvas and scales it:

- `Build()` creates the hot spots (boxes with ids) for the current page;
- `Render()` / `PaintAll()` draws them with the colours in `Skin`;
- `OnPointerPressed/Released`, `OnPointerMoved`, `OnKeyDown` hit-test against the same list;
- `Layout*` methods stack the page content and set `contentHeight` for scrolling.

When you add a button, give it an id, add it in `Build`, and handle the id in `Click`. Icons are vector paths in `Icons.cs`; no icon font is required.

## Adding a language or a string

1. Add the language code to `Strings.Languages` (order matters for the settings index).
2. Add one `|`-separated entry per language to the key in `Strings.Text`.
3. Run `rewind --self-test` or the `StringsTests` test; it fails when an entry has fewer than three columns, when a variant is empty, or when a placeholder is malformed.

Every entry carries English, Simplified Chinese and Traditional Chinese at least. Entries added after 2.0.0 may stop at those three: the other languages fall back to English, and Traditional Chinese falls back to the Simplified entry rather than to English.

## Adding a manifest field

Append it at the end of `ManifestDraft`/`ManifestFields` and to `ManifestFile.Write`, then read it with a default so older rows still load. Never rename or reorder existing fields; v1 and v2 share this file.

## Picture capture

With game previews enabled on Windows, `Platform/WindowsGameWindow.cs` reads only the foreground game client area. Frames up to 960×640 are cached in `screen-cache/<profile>.png` and can attach to a recently created step.

## Packaging

```bash
bash scripts/package.sh            # macOS / Linux
pwsh scripts/package.ps1           # Windows
```

Both publish six RIDs (`win-x64`, `win-arm64`, `osx-x64`, `osx-arm64`, `linux-x64`, `linux-arm64`) as self-contained single files, zip them and write `artifacts/SHA256SUMS.txt`.

Run `python scripts/smoke.py <executable-path>` with the game closed. This Python 3 smoke test exercises capture, deduplication, verification, restore, backup and watch against temporary folders.

After packaging, run `python3 scripts/verify_packages.py artifacts` with the output folder. It checks all six archives for SHA-256, contents, CRC, execute permissions and target architecture. Run native smoke tests separately.

## Release

The release tag must match `VERSION`, e.g. `v2.2.1`. The release workflow builds and tests before packaging six archives and computing checksums. Manual dispatch packages and verifies without publishing. Local macOS and Linux builds require `zip` for packaging.

## Style

- Four spaces, file-scoped namespaces, `var` where the type is obvious.
- Public types get a one-line summary; comments explain why, not what.
- Engine code must not reference Avalonia; the window must not parse save files.
- Keep the manifest field order and the canonical hash stable.
- Text files are UTF-8 without a BOM; line endings follow `.gitattributes`.

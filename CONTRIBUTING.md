# Contributing

Thanks for taking the time. This project is a save-file tool for *Into the Breach*: small, offline, and easy to reason about.

## Before you start

- Open an issue for anything bigger than a typo, so the shape of the change can be agreed first.
- Bug reports are much easier to act on with `log.txt` (Settings → Open log), the game build, the operating system, and `rewind --paths` output.
- Never attach save files or screenshots you do not want to make public.

## Set up

Install the .NET 10 SDK, then build and test the solution.

```bash
git clone https://github.com/Morrowind-Free/ITB-Rewind.git
cd ITB-Rewind
dotnet build Rewind.slnx
dotnet test tests/Rewind.Core.Tests/Rewind.Core.Tests.csproj
```

Tests use disposable saves and run without the game. On Windows, run `dotnet run --project tests/Rewind.Desktop.Smoke -c Release` for the desktop regression test. See the [development guide](docs/development.md) for packaging and native executable checks.

## What a good change looks like

- **Engine changes** (`src/Rewind.Core`) come with a test that fails before and passes after.
- **Window changes** keep the 464×664 design canvas and the existing colour tokens; check the result at 100% and 125% scaling, and with a long note.
- **Data format changes** include matching reader and writer updates, round-trip tests, rejection tests for missing required fields and updated documentation.
- **New text** carries English, Simplified Chinese and Traditional Chinese in `Strings.Text`; the other languages fall back to English. `rewind --self-test` must stay green.
- **Docs** exist in both languages: `docs/x.md` and `docs/x.zh.md`, cross-linked, and both kept true to the code.
- Keep Rewind offline. Limit writes to the [documented locations](SECURITY.md#what-it-touches).

## Commits and pull requests

- One topic per pull request; keep unrelated formatting out of it.
- Write commit subjects in the imperative, e.g. `Keep the note box inside the window at 125%`.
- Say what you tested and on which system in the pull request description.
- By contributing you agree that your work is released under the MIT licence.

## Reporting a security problem

Please do not open a public issue. See [SECURITY.md](SECURITY.md).

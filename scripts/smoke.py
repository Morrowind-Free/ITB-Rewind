"""Exercise a published Rewind executable against disposable saves only."""

import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile


def smoke(binary: Path, root: Path):
    saves = root / "save files"
    data = root / "records"
    profile = saves / "profile_Smoke"
    profile.mkdir(parents=True)
    env = dict(os.environ, REWIND_SAVE_DIR=str(saves), REWIND_DATA_DIR=str(data),
               ITB_GAME_DIR=str(root / "missing-game"))

    def run(*args, code=0):
        result = subprocess.run([binary, *args], env=env, cwd=root, capture_output=True,
                                timeout=45, encoding="utf-8", errors="replace")
        if result.returncode != code:
            raise RuntimeError(f"{args}: expected {code}, got {result.returncode}: "
                               f"{result.stdout} {result.stderr}")
        return result.stdout.strip()

    version = (Path(__file__).resolve().parents[1] / "VERSION").read_text().strip()
    assert run("--version") == f"Rewind {version}"
    assert run("--self-test") == "strings ok"
    assert json.loads(run("--list", "--json")) == []
    run("--capture", code=3)
    run("--install", "--uninstall", code=1)
    run("--install", "--game", "--force", code=1)

    save = profile / "saveData.lua"
    original = b'GameData = { ["seed"] = 40, }\nRegionData = { ["island"] = 0, }\n'
    save.write_bytes(b"GameData = {")
    run("--capture", code=1)
    save.write_bytes(original)
    (profile / "profile.lua").write_bytes(b"profile = {}")
    captured = json.loads(run("--capture", "--json"))
    assert captured["state"] == "created"
    assert json.loads(run("--capture", "--json"))["state"] == "same"
    assert json.loads(run("--list", "--json"))[0]["id"] == captured["id"]
    assert json.loads(run("--verify", "--json")) == {"count": 1, "issues": []}

    # A mistaken destination must never become a new save tree.
    for wrong in (data, data / "snapshots", data / "restore-backups", root / "typo"):
        run("--restore", captured["id"], "--save-dir", str(wrong), code=1)
        assert not (wrong / profile.name / "saveData.lua").exists()
    assert not (root / "typo").exists()

    other = saves / "profile_Second"
    other.mkdir()
    (other / "saveData.lua").write_bytes(original)
    run("--capture", code=1)
    run("--capture", "--profile", "profile_Second")
    later = original.replace(b"40", b"42")
    save.write_bytes(later)
    run("--restore", captured["id"])
    assert save.read_bytes() == original
    backups = list((data / "restore-backups" / profile.name).glob("*/saveData.lua"))
    assert len(backups) == 1 and backups[0].read_bytes() == later

    broken = data / "snapshots" / captured["id"] / "profile.lua"
    broken.write_bytes(b"changed")
    assert len(json.loads(run("--verify", "--json", code=1))["issues"]) == 1
    save.write_bytes(later)
    run("--restore", captured["id"], code=1)
    assert save.read_bytes() == later

    events = [json.loads(line) for line in run("--watch", "--seconds", "1", "--json").splitlines()]
    # Windows may expand a short (8.3) temp path when normalizing the save root.
    watched = Path(events[0]["watching"])
    assert watched.is_absolute() and watched.samefile(saves), (watched, saves)
    assert not watched.samefile(data), "The watcher must never target the records folder"
    assert events[-1]["count"] == 2 and not events[-1]["error"]
    undo = profile / "undoSave.lua"
    save.write_bytes(original)
    undo.write_bytes(b"undo = {}")
    run("--capture", "--profile", profile.name)
    rows = json.loads(run("--list", "--json"))
    assert len(rows) == 3
    assert any(row["health"] == "damaged" for row in rows)
    assert all(row["manual"] for row in rows)
    run("--restore", captured["id"], "--force", code=1)
    assert undo.read_bytes() == b"undo = {}"
    # Even explicit approval cannot override a missing integrity check.
    manifest = data / "snapshots" / captured["id"] / "manifest.lua"
    broken.write_bytes(b"profile = {}")
    lines = manifest.read_text(encoding="utf-8").splitlines()
    assert any(line.strip().startswith("files_hash = ") for line in lines)
    manifest.write_text("\n".join(line for line in lines if not line.strip().startswith("files_hash = ")), encoding="utf-8")
    run("--restore", captured["id"], "--force", code=1)
    assert undo.read_bytes() == b"undo = {}"
    # Never mix the temporary old board with the current profile or undo buffer.
    old = data / "incoming" / "previous.lua"
    old.write_bytes(later)
    old.with_suffix(".lua.profile").write_text(profile.name)
    run("--watch", "--seconds", "1", "--json")
    rotated, = [row for row in json.loads(run("--list", "--json")) if row["rotated"]]
    assert rotated["health"] == "unverified"
    run("--restore", rotated["id"], code=1)
    assert undo.read_bytes() == b"undo = {}"
    run("--restore", rotated["id"], "--force")
    assert not undo.exists() and save.read_bytes() == later
    assert (profile / "profile.lua").read_bytes() == b"profile = {}"

    # An explicitly named fake executable is used for locating scripts only.
    game = root / "test-game"
    (game / "scripts").mkdir(parents=True)
    exe = game / ("Breach.exe" if os.name == "nt" else "Breach")
    exe.write_bytes(b"test fixture")
    (game / "scripts" / "modloader.lua").write_bytes(b"")
    run("--install", "--game", str(exe))
    init = game / "mods" / "rewind" / "scripts" / "init.lua"
    init.write_bytes(b"-- custom")
    run("--install", "--game", str(exe), "--force", code=1)
    assert init.read_bytes() == b"-- custom"
    run("--uninstall", "--game", str(exe))
    assert init.read_bytes() == b"-- custom"
    print(f"Portable smoke passed: {version}")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="rewind-smoke-") as directory:
        smoke(Path(sys.argv[1]).resolve(strict=True), Path(directory))

"""Validate portable archives on any build host, without executing target binaries."""

import hashlib
import struct
import sys
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
VERSION = (REPO / "VERSION").read_text(encoding="utf-8").strip()


def require(condition, message):
    if not condition:
        raise ValueError(message)


def validate_archive(path, platform, arch):
    windows = platform == "win"
    arm = arch == "arm64"
    exe = "rewind.exe" if windows else "rewind"
    with zipfile.ZipFile(path) as z:
        require(sorted(z.namelist()) == ["LICENSE", "README-portable.txt", exe],
                f"{path}: unexpected files or duplicate entries")
        for source in (REPO / "LICENSE", REPO / "docs" / "README-portable.txt"):
            actual = z.read(source.name).replace(b"\r\n", b"\n")
            require(actual == source.read_bytes().replace(b"\r\n", b"\n"),
                    f"{path}: mismatched {source.name}")
        if not windows:
            info = z.getinfo(exe)
            require(info.create_system == 3 and (info.external_attr >> 16) & 0o111 == 0o111,
                    f"{path}: missing Unix execute permissions")

        # Read through EOF so zipfile checks the CRC of the entire executable.
        with z.open(exe) as binary:
            header = binary.read(65536)
            while binary.read(1024 * 1024):
                pass
        if windows:
            offset = struct.unpack_from("<I", header, 60)[0]
            valid = (header.startswith(b"MZ") and header[offset:offset + 4] == b"PE\x00\x00"
                     and struct.unpack_from("<H", header, offset + 4)[0] == (0xAA64 if arm else 0x8664))
        elif platform == "linux":
            valid = (header.startswith(b"\x7fELF\x02\x01")
                     and struct.unpack_from("<H", header, 18)[0] == (183 if arm else 62))
        else:
            valid = (header.startswith(b"\xcf\xfa\xed\xfe")
                     and struct.unpack_from("<I", header, 4)[0] == (0x100000C if arm else 0x1000007))
        require(valid, f"{path}: incorrect executable format or architecture")


def verify(folder):
    names = {f"rewind-{VERSION}-{os}-{arch}.zip": (os, arch)
             for os in ("win", "linux", "osx") for arch in ("x64", "arm64")}
    require({p.name for p in folder.glob(f"rewind-{VERSION}-*.zip")} == set(names),
            "Unexpected or missing archive for this version")
    lines = (folder / "SHA256SUMS.txt").read_text(encoding="utf-8-sig").splitlines()
    require(len(lines) == len(names), "Expected six checksums")
    for line in lines:
        digest, name = line.split("  ", 1)
        require(name in names, f"Unexpected or duplicate archive {name}")
        path = folder / name
        require(hashlib.sha256(path.read_bytes()).hexdigest() == digest, f"{name}: SHA-256 mismatch")
        validate_archive(path, *names.pop(name))
        print(f"Verified {name}")


if __name__ == "__main__":
    verify(Path(sys.argv[1]))

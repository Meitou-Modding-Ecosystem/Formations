"""Writes Formations/Formations.mod: an FCS type-17 data mod with no records whose header carries Formations/description.txt (the usage
the game's Mods page shows). Run after changing the text: python tools/write-mod-header.py"""
import pathlib
import struct

root = pathlib.Path(__file__).resolve().parent.parent / "Formations"
description = (root / "description.txt").read_text(encoding="utf-8").replace("\r\n", "\n").rstrip("\n").encode()
if len(description) >= 2048:
    raise SystemExit("description.txt must stay under 2048 bytes (the launcher cuts longer header strings)")


def string(value: bytes) -> bytes:
    return struct.pack("<I", len(value)) + value


# Type 17, header length, then the header (version 1, author, description, dependencies, references), next id 0, record count 0.
header = struct.pack("<i", 1) + string(b"Meitou Modding Ecosystem") + string(description) + string(b"") + string(b"")
(root / "Formations.mod").write_bytes(struct.pack("<ii", 17, len(header)) + header + struct.pack("<ii", 0, 0))

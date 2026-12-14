"""Read a SAI APKS or pulled split APKs as one local, editable APK.

The game's InstallPack asset split is merged into base. Android resource
configuration splits are omitted because their resource tables cannot be
concatenated; the base APK's default resources remain available.
"""

from __future__ import annotations

from contextlib import ExitStack
from pathlib import Path
from zipfile import ZipFile, ZIP_STORED
import struct
import shutil


def _strings(chunk: bytes) -> list[str]:
    _, header, _ = struct.unpack_from("<HHI", chunk)
    count, _, flags, start, _ = struct.unpack_from("<5I", chunk, 8)
    result = []

    def length(pos: int, utf8: bool) -> tuple[int, int]:
        if utf8:
            value = chunk[pos]
            pos += 1
            if value & 128:
                value = ((value & 127) << 8) | chunk[pos]
                pos += 1
        else:
            value = struct.unpack_from("<H", chunk, pos)[0]
            pos += 2
            if value & 32768:
                value = ((value & 32767) << 16) | struct.unpack_from("<H", chunk, pos)[0]
                pos += 2
        return value, pos

    for index in range(count):
        pos = start + struct.unpack_from("<I", chunk, header + index * 4)[0]
        size, pos = length(pos, bool(flags & 256))
        if flags & 256:
            size, pos = length(pos, True)
            result.append(chunk[pos : pos + size].decode("utf-8"))
        else:
            result.append(chunk[pos : pos + 2 * size].decode("utf-16-le"))
    return result


def standalone_manifest(data: bytes) -> bytes:
    chunks = []
    pos = 8
    pool: list[str] | None = None
    skip_depth = 0
    removed_metadata = 0
    removed_attributes = 0
    while pos < len(data):
        kind, header, size = struct.unpack_from("<HHI", data, pos)
        if size < 8 or pos + size > len(data):
            raise ValueError("Invalid binary AndroidManifest.xml")
        chunk = bytearray(data[pos : pos + size])
        pos += size
        if kind == 1:
            pool = _strings(chunk)
        if skip_depth:
            if kind == 0x102:
                skip_depth += 1
            elif kind == 0x103:
                skip_depth -= 1
            continue
        if kind == 0x102 and pool is not None:
            tag = pool[struct.unpack_from("<I", chunk, 20)[0]]
            offset, attr_size, count = struct.unpack_from("<HHH", chunk, 24)
            if attr_size != 20:
                raise ValueError("Unexpected manifest attribute size")
            attrs = [
                chunk[16 + offset + i * 20 : 16 + offset + (i + 1) * 20]
                for i in range(count)
            ]

            def name(attr: bytes) -> str:
                return pool[struct.unpack_from("<I", attr, 4)[0]]

            def raw_value(attr: bytes) -> str | None:
                index = struct.unpack_from("<I", attr, 8)[0]
                return pool[index] if index != 0xFFFFFFFF else None

            if tag == "meta-data" and any(
                name(attr) == "name"
                and raw_value(attr) in (
                    "com.android.vending.splits",
                    "com.android.vending.splits.required",
                )
                for attr in attrs
            ):
                skip_depth = 1
                removed_metadata += 1
                continue
            if tag == "manifest":
                keep = [
                    i for i, attr in enumerate(attrs)
                    if name(attr) not in ("requiredSplitTypes", "splitTypes")
                ]
                for loc in (30, 32, 34):
                    index = struct.unpack_from("<H", chunk, loc)[0]
                    if index:
                        struct.pack_into(
                            "<H", chunk, loc,
                            keep.index(index - 1) + 1 if index - 1 in keep else 0,
                        )
                removed_attributes += count - len(keep)
                chunk = (
                    chunk[: 16 + offset]
                    + b"".join(attrs[i] for i in keep)
                    + chunk[16 + offset + 20 * count :]
                )
                struct.pack_into("<H", chunk, 28, len(keep))
                struct.pack_into("<I", chunk, 4, len(chunk))
        chunks.append(chunk)
    if skip_depth or not (removed_metadata and removed_attributes):
        raise ValueError("APK split requirements were not found or could not be removed")
    body = b"".join(chunks)
    return struct.pack("<HHI", 3, 8, len(body) + 8) + body


def merge_apks(source: Path, destination: Path) -> dict[str, int]:
    """Merge a SAI .apks file into an unsigned standalone Android APK."""
    source = Path(source)
    destination = Path(destination)
    with ExitStack() as stack:
        outer = stack.enter_context(ZipFile(source))
        entries = {entry.filename: entry for entry in outer.infolist()}
        if "base.apk" not in entries:
            raise ValueError("APKS does not contain base.apk")
        base = stack.enter_context(ZipFile(outer.open("base.apk")))
        if len(entries) == 1 and "assets/DataLocal.pack" in base.namelist() and any(
            name.startswith("lib/") for name in base.namelist()
        ):
            with outer.open("base.apk") as reader, open(destination, "wb") as writer:
                shutil.copyfileobj(reader, writer)
            return {"base": len(base.namelist()), "assets": 1, "libraries": 1}
        install_name = next(
            (name for name in entries if name in ("split_InstallPack.apk", "InstallPack.apk")),
            None,
        )
        install = stack.enter_context(ZipFile(outer.open(install_name))) if install_name else None
        abi_names = [
            name for name in entries
            if name.startswith("split_config.") and ("arm64" in name or "armeabi" in name)
        ]
        if not abi_names:
            raise ValueError("APKS has no supported ARM native library split")
        abi_splits = [stack.enter_context(ZipFile(outer.open(name))) for name in abi_names]
        out = stack.enter_context(ZipFile(destination, "w"))
        seen: set[str] = set()
        counts = {"base": 0, "assets": 0, "libraries": 0}
        for entry in base.infolist():
            if entry.filename.startswith("META-INF/") and entry.filename.upper().endswith(
                (".RSA", ".SF", ".DSA", ".EC", "MANIFEST.MF")
            ):
                continue
            data = base.read(entry)
            if entry.filename == "AndroidManifest.xml":
                data = standalone_manifest(data)
            out.writestr(entry, data)
            seen.add(entry.filename)
            counts["base"] += 1
        if install:
            for entry in install.infolist():
                if not entry.filename.startswith("assets/") or entry.is_dir():
                    continue
                if entry.filename in seen:
                    raise ValueError(f"Conflicting asset: {entry.filename}")
                out.writestr(entry, install.read(entry))
                seen.add(entry.filename)
                counts["assets"] += 1
        for split in abi_splits:
            for entry in split.infolist():
                if not entry.filename.startswith("lib/") or entry.is_dir():
                    continue
                if entry.filename in seen:
                    raise ValueError(f"Conflicting native library: {entry.filename}")
                out.writestr(entry.filename, split.read(entry), compress_type=ZIP_STORED)
                seen.add(entry.filename)
                counts["libraries"] += 1
        if not counts["assets"] or not counts["libraries"]:
            raise ValueError("Missing InstallPack assets or native libraries")
        return counts

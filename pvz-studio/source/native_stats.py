"""Version-locked ARM64 hooks for per-plant health and damage scaling.

The code bytes below were assembled for the exact libpvz.so SHA in core.py.
Each entry branch replays its displaced instruction before returning.  The
tables live in the unused read-only .text cave; they are filled at APK export.
"""
from __future__ import annotations

import struct


CAVE_VA = 0x2C11128
CAVE_OFFSET = 46190888
HEALTH_TABLE_VA = 0x2C11C00
DAMAGE_TABLE_VA = 0x2C11D00
PLANT_COUNT = 53

# name: (entry virtual address, original first instruction, code address, code)
HOOKS = {
    "health": (
        0x1BF7F38, "48d03bd5", 0x2C11200,
        "e81f40f9093940b93fd50071e20000540a0000904a0130914b5969b86b0000340b5500b90b5900b948d03bd5449bbf17",
    ),
    "range": (
        0x1BF96AC, "e01f40b9", 0x2C11280,
        "e01f40b9e80340f9093940b93fd50071220100540a0000904a0134914b5969b87f9101718000005429050011293d10530000092affa0bf17",
    ),
    "projectile": (
        0x1C45848, "e00740b9", 0x2C11300,
        "e00740b9e80f40f9098940b9291d10120000092a4ed1c017",
    ),
    "take_damage": (
        0x1D228F8, "ffc300d1", 0x2C11380,
        "485c1053e8010034080500511fd50071820100540900009029013491295968b82a7ca99b8b0c80d24a09cb9aeb7b40b25f010beb4a918b9ae1030a2a423c0012ffc300d14e45c417",
    ),
    "row_damage": (
        0x1BF9A54, "ff4302d1", 0x2C11400,
        "083840b91fd50071220100540900009029013491295968b83f9101718000005408050011083d10534200082aff4302d18aa1bf17",
    ),
}


def file_offset(va: int) -> int:
    return CAVE_OFFSET + (va - CAVE_VA)


def branch(source: int, destination: int) -> bytes:
    distance = destination - source
    if distance % 4 or not -(1 << 27) <= distance < (1 << 27):
        raise ValueError("ARM64 branch target is out of range")
    return struct.pack("<I", 0x14000000 | ((distance // 4) & 0x3FFFFFF))


def validate_original(library: bytes, va_to_offset) -> None:
    for entry_va, original, code_va, code in HOOKS.values():
        start = va_to_offset(entry_va)
        if library[start:start + 4] != bytes.fromhex(original):
            raise ValueError("식물 능력치 함수의 원본 바이트가 예상과 다릅니다.")
        offset = file_offset(code_va)
        blob = bytes.fromhex(code)
        if library[offset:offset + len(blob)] != bytes(len(blob)):
            raise ValueError("식물 능력치 패치 공간이 비어 있지 않습니다.")
    for table_va in (HEALTH_TABLE_VA, DAMAGE_TABLE_VA):
        offset = file_offset(table_va)
        size = PLANT_COUNT * 4
        if library[offset:offset + size] != bytes(size):
            raise ValueError("식물 능력치 테이블 공간이 비어 있지 않습니다.")


def apply_hooks(result: bytearray, health: list[int], damage_percent: list[int], va_to_offset) -> None:
    if len(health) != PLANT_COUNT or len(damage_percent) != PLANT_COUNT:
        raise ValueError("식물 능력치 테이블 길이가 맞지 않습니다.")
    enabled = {"health"} if any(health) else set()
    if any(value != 100 for value in damage_percent):
        enabled.update(("range", "projectile", "take_damage", "row_damage"))
    for name in enabled:
        entry_va, _original, code_va, code = HOOKS[name]
        entry_offset = va_to_offset(entry_va)
        result[entry_offset:entry_offset + 4] = branch(entry_va, code_va)
        code_offset = file_offset(code_va)
        blob = bytes.fromhex(code)
        result[code_offset:code_offset + len(blob)] = blob
    if "health" in enabled:
        struct.pack_into("<53I", result, file_offset(HEALTH_TABLE_VA), *health)
    if "range" in enabled:
        struct.pack_into("<53I", result, file_offset(DAMAGE_TABLE_VA), *damage_percent)


for _entry, _original, _code_va, _code in HOOKS.values():
    assert len(bytes.fromhex(_code)) < 0x80
    assert file_offset(_code_va) >= CAVE_OFFSET + 32  # existing quick-fire hook
assert file_offset(DAMAGE_TABLE_VA) + PLANT_COUNT * 4 < file_offset(0x2C12000)

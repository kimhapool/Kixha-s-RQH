"""Version-locked editor for Plants vs. Zombies FREE 3.19.0 (ARM64)."""
from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile, ZIP_STORED
import hashlib
import io
import re
import shutil
import struct
import subprocess

import native_stats

from apk_packaging import standalone_manifest


PACKAGE = "com.ea.game.pvzfree_row"
LIBRARY = "lib/arm64-v8a/libpvz.so"
LIB_SHA256 = "a15853e728f47f403b1a74eb3f6cc9b52efd3b04c9a1141fa569d5b5bea00278"
PLANT_OFFSET, PLANT_STRIDE, PLANT_COUNT = 51108048, 48, 53
ZOMBIE_OFFSET, ZOMBIE_STRIDE, ZOMBIE_COUNT = 51137232, 32, 33
UNLOCK_OFFSET = 28825044
UNLOCK_ORIGINAL = bytes.fromhex("ff0301d1fd7b03a9fdc30091")
UNLOCK_PATCH = bytes.fromhex("3fd40071e0279f1ac0035fd6")  # 0 <= seed type < 53
# Peashooter can restart its shooting animation before the projectile is emitted
# when mLaunchRate is shorter than the animation. Guard the live animation at
# FindTargetAndFire's entry, replaying the displaced prologue in unused .text.
FIRE_ENTRY_OFFSET = 29319624
FIRE_CAVE_OFFSET = 46190888
FIRE_ENTRY_ORIGINAL = bytes.fromhex("ffc301d1")
FIRE_ENTRY_PATCH = bytes.fromhex("d85b4014")
FIRE_CAVE_PATCH = bytes.fromhex(
    "083840b9a800003508a440b96800003400008052c0035fd6ffc301d122a4bf17"
)

PLANT_KEYS = """PEASHOOTER SUNFLOWER CHERRY_BOMB WALL_NUT POTATO_MINE SNOW_PEA CHOMPER REPEATER PUFF_SHROOM SUN_SHROOM FUME_SHROOM GRAVE_BUSTER HYPNO_SHROOM SCAREDY_SHROOM ICE_SHROOM DOOM_SHROOM LILY_PAD SQUASH THREEPEATER TANGLE_KELP JALAPENO SPIKEWEED TORCHWOOD TALL_NUT SEA_SHROOM PLANTERN CACTUS BLOVER SPLIT_PEA STARFRUIT PUMPKIN MAGNET_SHROOM CABBAGE_PULT FLOWER_POT KERNEL_PULT COFFEE_BEAN GARLIC UMBRELLA_LEAF MARIGOLD MELON_PULT GATLING_PEA TWIN_SUNFLOWER GLOOM_SHROOM CATTAIL WINTER_MELON GOLD_MAGNET SPIKEROCK COB_CANNON IMITATER EXPLODE_O_NUT GIANT_WALLNUT SPROUT REPEATER""".split()
ZOMBIE_KEYS = """ZOMBIE FLAG_ZOMBIE CONEHEAD_ZOMBIE POLE_VAULTING_ZOMBIE BUCKETHEAD_ZOMBIE NEWSPAPER_ZOMBIE SCREEN_DOOR_ZOMBIE FOOTBALL_ZOMBIE DANCING_ZOMBIE BACKUP_DANCER DUCKY_TUBE_ZOMBIE SNORKEL_ZOMBIE ZOMBONI ZOMBIE_BOBSLED_TEAM DOLPHIN_RIDER_ZOMBIE JACK_IN_THE_BOX_ZOMBIE BALLOON_ZOMBIE DIGGER_ZOMBIE POGO_ZOMBIE ZOMBIE_YETI BUNGEE_ZOMBIE LADDER_ZOMBIE CATAPULT_ZOMBIE GARGANTUAR IMP BOSS ZOMBIE ZOMBIE ZOMBIE ZOMBIE ZOMBIE ZOMBIE REDEYED_GARGANTUAR""".split()

PLANT_FIELDS = {"cost": (24, "햇빛 비용", 0, 9999),
                "recharge": (28, "재사용 시간 · 프레임", 0, 60000),
                "action": (36, "동작 주기 · 프레임", 0, 60000),
                "health": (None, "체력", 1, 1000000),
                "damage_percent": (None, "공격 피해 배율 · %", 0, 10000)}
ZOMBIE_FIELDS = {"value": (8, "웨이브 비용", 0, 9999),
                 "start_level": (12, "첫 등장 레벨", 1, 99),
                 "weight": (16, "등장 가중치", 0, 9999),
                 "first_wave": (20, "첫 등장 웨이브", 0, 9999)}

HEALTH_DEFAULTS = {3: 4000, 23: 8000, 30: 4000, 36: 400,
                   46: 450, 49: 4000, 50: 4000}


def default_health(index: int) -> int:
    return HEALTH_DEFAULTS.get(index, 300)


def run(args: list[str]) -> None:
    p = subprocess.run(args, capture_output=True, text=True, errors="replace")
    if p.returncode:
        raise RuntimeError(f"{' '.join(args[:2])} 실패:\n{p.stderr[-1200:] or p.stdout[-1200:]}")


def tool_paths() -> tuple[Path, Path, Path]:
    here = Path(__file__).resolve().parent
    roots = [here, here.parent / "BattleCatsUnitStudio", here.parent / "BattleCatsUnitStudio" / "dist-v5" / "BattleCatsUnitStudio"]
    if getattr(__import__("sys"), "frozen", False):
        roots.insert(0, Path(__import__("sys")._MEIPASS))
    for root in roots:
        sdk = root / "tools" / "android"
        java = root / "tools" / "java" / "bin" / "keytool.exe"
        if (sdk / "zipalign.exe").exists() and (sdk / "apksigner.bat").exists() and java.exists():
            return sdk / "zipalign.exe", sdk / "apksigner.bat", java
    raise RuntimeError("Android 빌드 도구를 찾지 못했습니다. 배포 폴더의 tools를 확인하세요.")


def load_apk_parts(path: Path) -> tuple[bytes, bytes]:
    if path.suffix.lower() == ".apks":
        with ZipFile(path) as outer:
            base = outer.read("base.apk")
            split_name = next((n for n in outer.namelist() if "arm64" in n and n.endswith(".apk")), None)
            if split_name is None:
                raise ValueError("ARM64 분할 APK가 없습니다.")
            split = outer.read(split_name)
    else:
        base = path.read_bytes()
        split = base
    with ZipFile(io.BytesIO(split)) as z:
        if LIBRARY not in z.namelist():
            raise ValueError("libpvz.so가 없습니다. ARM64 설치본을 선택하세요.")
    return base, split


@dataclass
class Change:
    kind: str
    index: int
    fields: dict[str, int] = field(default_factory=dict)
    name: str = ""
    copied_from: int | None = None


class Project:
    def __init__(self, source: Path):
        self.source = Path(source)
        self.base, self.split = load_apk_parts(self.source)
        with ZipFile(io.BytesIO(self.split)) as z:
            self.library = z.read(LIBRARY)
        if hashlib.sha256(self.library).hexdigest() != LIB_SHA256:
            raise ValueError("지원하는 PvZ FREE 3.19.0 ARM64 라이브러리와 다릅니다. 이 버전에서만 정확한 위치에 수정할 수 있습니다.")
        if self.library[UNLOCK_OFFSET:UNLOCK_OFFSET + 12] != UNLOCK_ORIGINAL:
            raise ValueError("식물 해금 함수의 원본 바이트가 예상과 다릅니다.")
        if (self.library[FIRE_ENTRY_OFFSET:FIRE_ENTRY_OFFSET + 4] != FIRE_ENTRY_ORIGINAL
                or self.library[FIRE_CAVE_OFFSET:FIRE_CAVE_OFFSET + len(FIRE_CAVE_PATCH)] != bytes(len(FIRE_CAVE_PATCH))):
            raise ValueError("발사 함수의 원본 바이트가 예상과 다릅니다.")
        native_stats.validate_original(self.library, lambda va: va - 0x4000)
        for i in range(PLANT_COUNT):
            expected = i if i < 53 else 0
            if struct.unpack_from("<I", self.library, PLANT_OFFSET + i * PLANT_STRIDE)[0] != expected:
                raise ValueError("식물 데이터 위치를 확인할 수 없습니다.")
        for i in range(ZOMBIE_COUNT):
            if struct.unpack_from("<I", self.library, ZOMBIE_OFFSET + i * ZOMBIE_STRIDE)[0] != i:
                raise ValueError("좀비 데이터 위치를 확인할 수 없습니다.")
        self.changes: dict[tuple[str, int], Change] = {}
        self.unlock_all = False
        self.english = self._english_names()

    def _english_names(self) -> dict[str, str]:
        with ZipFile(io.BytesIO(self.base)) as z:
            text = z.read("assets/en.lproj/properties/LawnStrings.txt").decode("utf-16")
        return {m.group(1): m.group(2).strip() for m in re.finditer(r"\[([A-Z0-9_]+)\]\s*\n([^\r\n]+)", text)}

    def key(self, kind: str, index: int) -> str:
        return (PLANT_KEYS if kind == "plant" else ZOMBIE_KEYS)[index]

    def name(self, kind: str, index: int) -> str:
        key = self.key(kind, index)
        change = self.changes.get((kind, index))
        return change.name if change and change.name else self.english.get(key, key.replace("_", " ").title())

    def values(self, kind: str, index: int) -> dict[str, int]:
        fields = PLANT_FIELDS if kind == "plant" else ZOMBIE_FIELDS
        base = (PLANT_OFFSET + index * PLANT_STRIDE) if kind == "plant" else (ZOMBIE_OFFSET + index * ZOMBIE_STRIDE)
        result = {key: struct.unpack_from("<I", self.library, base + spec[0])[0]
                  for key, spec in fields.items() if spec[0] is not None}
        if kind == "plant":
            result["health"] = default_health(index)
            result["damage_percent"] = 100
        change = self.changes.get((kind, index))
        if change:
            result.update(change.fields)
        return result

    def set_change(self, change: Change) -> None:
        maximum = PLANT_COUNT if change.kind == "plant" else ZOMBIE_COUNT
        if not 0 <= change.index < maximum:
            raise ValueError("개체 번호가 범위를 벗어났습니다.")
        fields = PLANT_FIELDS if change.kind == "plant" else ZOMBIE_FIELDS
        for key, value in change.fields.items():
            if key not in fields or not fields[key][2] <= value <= fields[key][3]:
                raise ValueError(f"{key} 값이 범위를 벗어났습니다.")
        if change.name and ("\n" in change.name or "\r" in change.name or len(change.name) > 40):
            raise ValueError("이름은 40자 이하의 한 줄로 입력하세요.")
        if change.name and (PLANT_KEYS if change.kind == "plant" else ZOMBIE_KEYS).count(self.key(change.kind, change.index)) > 1:
            raise ValueError("이 개체는 다른 슬롯과 표시 이름을 공유합니다. 이름을 바꾸지 않고 능력치를 편집하세요.")
        self.changes[(change.kind, change.index)] = change

    def _patched_library(self) -> bytes:
        result = bytearray(self.library)
        for (kind, index), change in self.changes.items():
            base = (PLANT_OFFSET + index * PLANT_STRIDE) if kind == "plant" else (ZOMBIE_OFFSET + index * ZOMBIE_STRIDE)
            fields = PLANT_FIELDS if kind == "plant" else ZOMBIE_FIELDS
            for key, value in change.fields.items():
                if fields[key][0] is not None:
                    struct.pack_into("<I", result, base + fields[key][0], value)
            if change.copied_from is not None and kind == "plant":
                src = PLANT_OFFSET + change.copied_from * PLANT_STRIDE
                # Shared animation and subclass; game logic still follows the destination ID.
                for offset in (16, 32):
                    result[base + offset:base + offset + 4] = self.library[src + offset:src + offset + 4]
            elif change.copied_from is not None and kind == "zombie":
                src = ZOMBIE_OFFSET + change.copied_from * ZOMBIE_STRIDE
                result[base + 4:base + 8] = self.library[src + 4:src + 8]
        if self.unlock_all:
            result[UNLOCK_OFFSET:UNLOCK_OFFSET + 12] = UNLOCK_PATCH
        if 0 < self.values("plant", 0)["action"] < 50:
            result[FIRE_ENTRY_OFFSET:FIRE_ENTRY_OFFSET + 4] = FIRE_ENTRY_PATCH
            result[FIRE_CAVE_OFFSET:FIRE_CAVE_OFFSET + len(FIRE_CAVE_PATCH)] = FIRE_CAVE_PATCH
        health = [0] * PLANT_COUNT
        damage_percent = [100] * PLANT_COUNT
        for index in range(PLANT_COUNT):
            change = self.changes.get(("plant", index))
            if change:
                health[index] = change.fields.get("health", 0)
                damage_percent[index] = change.fields.get("damage_percent", 100)
        native_stats.apply_hooks(result, health, damage_percent, lambda va: va - 0x4000)
        return bytes(result)

    def _patched_strings(self, filename: str, original: bytes) -> bytes:
        text = original.decode("utf-16")
        for (kind, index), change in self.changes.items():
            if not change.name:
                continue
            key = self.key(kind, index)
            text, count = re.subn(rf"(\[{re.escape(key)}\]\s*\n)[^\r\n]+", lambda m: m.group(1) + change.name, text, count=1)
            if not count and filename.endswith("en.lproj/properties/LawnStrings.txt"):
                raise ValueError(f"이름 항목 {key}를 찾지 못했습니다.")
        return text.encode("utf-16")

    def export(self, destination: Path, progress=lambda message: None) -> Path:
        if not self.changes and not self.unlock_all:
            raise ValueError("저장된 변경이 없습니다.")
        destination = Path(destination).resolve()
        destination.parent.mkdir(parents=True, exist_ok=True)
        patched = self._patched_library()
        with TemporaryDirectory(prefix="pvzstudio-") as temp:
            unsigned = Path(temp) / "unsigned.apk"
            aligned = Path(temp) / "aligned.apk"
            progress("단일 APK 구성 중")
            with ZipFile(io.BytesIO(self.base)) as base, ZipFile(io.BytesIO(self.split)) as split, ZipFile(unsigned, "w") as out:
                seen = set()
                for entry in base.infolist():
                    if entry.filename.startswith("META-INF/") and entry.filename.upper().endswith((".RSA", ".SF", ".DSA", ".EC", "MANIFEST.MF")):
                        continue
                    data = base.read(entry)
                    if entry.filename == "AndroidManifest.xml" and self.source.suffix.lower() == ".apks":
                        data = standalone_manifest(data)
                    if entry.filename.endswith(".lproj/properties/LawnStrings.txt") and any(c.name for c in self.changes.values()):
                        data = self._patched_strings(entry.filename, data)
                    if entry.filename == LIBRARY:
                        data = patched
                    out.writestr(entry, data)
                    seen.add(entry.filename)
                if LIBRARY not in seen:
                    for entry in split.infolist():
                        if entry.filename.startswith("lib/") and entry.filename not in seen and not entry.is_dir():
                            out.writestr(entry.filename, patched if entry.filename == LIBRARY else split.read(entry), compress_type=ZIP_STORED)
                            seen.add(entry.filename)
            progress("APK 정렬 중")
            zipalign, apksigner, keytool = tool_paths()
            run([str(zipalign), "-P", "16", "-f", "4", str(unsigned), str(aligned)])
            key = Path.home() / "AppData/Local/PvZStudio/signing.jks"
            key.parent.mkdir(parents=True, exist_ok=True)
            password = "PvZStudio-Local-Key"
            if not key.exists():
                run([str(keytool), "-genkeypair", "-keystore", str(key), "-alias", "pvzstudio", "-keyalg", "RSA", "-keysize", "3072", "-validity", "10000", "-storepass", password, "-keypass", password, "-dname", "CN=PvZ Studio, O=Local"])
            progress("APK 서명 및 검사 중")
            run([str(apksigner), "sign", "--ks", str(key), "--ks-key-alias", "pvzstudio", "--ks-pass", f"pass:{password}", "--key-pass", f"pass:{password}", "--out", str(destination), str(aligned)])
            run([str(apksigner), "verify", "--verbose", str(destination)])
        progress("완료")
        return destination

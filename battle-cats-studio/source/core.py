"""Korean Battle Cats 16.0.0 character editor backend."""

from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path
from tempfile import TemporaryDirectory
from typing import Callable
import subprocess
import zipfile
import os

import tbcml
from abilities import ABILITIES, ABILITY_BY_KEY
from packaging import merge_apks
from shop import ShopComposer
from gacha import GachaComposer


PACKAGE = "jp.co.ponos.battlecatskr"
VERSION = "16.0.0"
FIELDS = ("hp", "attack_1_damage", "attack_interval", "speed", "attack_range", "cost", "recharge_time")
Progress = Callable[[str], None]


@dataclass
class CatInfo:
    cat_id: int
    name: str
    rarity: int
    available: bool


@dataclass
class Change:
    source_id: int
    destination_id: int
    name: str | None = None
    stats: dict[str, int] = field(default_factory=dict)
    form_index: int = 0
    abilities: dict[str, int | bool] = field(default_factory=dict)

    @property
    def is_clone(self) -> bool:
        return self.source_id != self.destination_id


def run(args: list[str]) -> str:
    env = os.environ.copy()
    bundled_java = Path(__file__).resolve().parent / "tools" / "java" / "bin"
    if bundled_java.exists():
        env["PATH"] = str(bundled_java) + os.pathsep + env.get("PATH", "")
        env["JAVA_HOME"] = str(bundled_java.parent)
    proc = subprocess.run(args, capture_output=True, text=True, errors="replace", env=env)
    if proc.returncode:
        raise RuntimeError((proc.stderr or proc.stdout or "도구 실행 실패").strip())
    return proc.stdout.strip()


def tool_paths() -> tuple[Path, Path, Path]:
    root = Path(__file__).resolve().parent
    sdk_roots = [root / "tools" / "android",
        Path.home() / "AppData/Local/Packages/OpenAI.Codex_2p2nqsd0c76g0/LocalCache/Local/Android/Sdk/build-tools/36.0.0"]
    normal_sdk = Path.home() / "AppData/Local/Android/Sdk/build-tools"
    if normal_sdk.exists():
        sdk_roots.extend(sorted(normal_sdk.iterdir(), reverse=True))
    sdk = next((p for p in sdk_roots if (p / "zipalign.exe").exists() and (p / "apksigner.bat").exists()), None)
    keys = [root / "tools" / "java" / "bin" / "keytool.exe"]
    keys.extend(Path("C:/Program Files/Microsoft").glob("jdk-*/bin/keytool.exe"))
    keytool = next((p for p in keys if p.exists()), None)
    if sdk is None or keytool is None:
        raise RuntimeError("Android build-tools 또는 Java keytool이 없습니다.")
    return sdk / "zipalign.exe", sdk / "apksigner.bat", keytool


class Project:
    def __init__(self, source: Path, progress: Progress = lambda _: None):
        self.source = Path(source)
        self.progress = progress
        self.temp = TemporaryDirectory(prefix="bcunit-")
        self.work = Path(self.temp.name)
        self.changes: list[Change] = []
        self.apk: tbcml.Apk | None = None
        self.packs: tbcml.GamePacks | None = None
        self.catalog: list[CatInfo] = []
        self.shop_enabled = True
        self.gacha_enabled = True
        self.shop: ShopComposer | None = None
        self.gacha: GachaComposer | None = None
        try:
            self._open()
        except Exception:
            self.close()
            raise

    def close(self) -> None:
        self.temp.cleanup()

    def _open(self) -> None:
        if not self.source.is_file():
            raise FileNotFoundError(self.source)
        if self.source.suffix.lower() == ".apks":
            self.progress("APKS 병합 중")
            apk_file = self.work / "merged.apk"
            merge_apks(self.source, apk_file)
        elif self.source.suffix.lower() == ".apk":
            apk_file = self.source
            with zipfile.ZipFile(apk_file) as archive:
                if "assets/DataLocal.pack" not in archive.namelist():
                    raise ValueError("기본 APK만 있습니다. InstallPack을 포함한 APKS를 선택하세요.")
        else:
            raise ValueError("APK 또는 APKS 파일을 선택하세요.")
        self.progress("게임 데이터 추출 중")
        apk, result = tbcml.Apk.from_pkg_path(str(apk_file),
            cc_overwrite=tbcml.CountryCode.KR,
            gv_overwrite=tbcml.GameVersion.from_string(VERSION),
            pkg_folder=tbcml.Path(str(self.work / "game")), skip_signature_check=True)
        if apk is None or not result:
            raise RuntimeError(str(getattr(result, "error", "APK 인식 실패")))
        if str(apk.game_version) != VERSION or apk.country_code != tbcml.CountryCode.KR:
            raise ValueError("한국판 16.0.0 설치본만 지원합니다.")
        loader = tbcml.ModLoader("kr", VERSION)
        loader.initialize_apk(apk=apk, use_apktool=False, decode_resources=False, download_server_files=False)
        self.apk = apk
        self.packs = loader.get_game_packs()
        self.shop = ShopComposer(self.packs)
        self.gacha = GachaComposer(self.packs)
        total = tbcml.Cat.get_total_cats(self.packs)
        if total is None or total < 800:
            raise ValueError("한국판 16.0.0 캐릭터 데이터가 아닙니다.")
        self.progress("캐릭터 목록 구성 중")
        buy = self.packs.get_csv("unitbuy.csv")
        if buy is None:
            raise ValueError("unitbuy.csv를 찾지 못했습니다.")
        for cat_id in range(total):
            csv = tbcml.Cat.get_name_csv(self.packs, cat_id)[1]
            name = csv.lines[0][0].replace("＠", "").strip() if csv and csv.lines and csv.lines[0] else ""
            cat = tbcml.Cat(cat_id)
            cat.read_unit_buy_csv(buy)
            info = cat.get_unitbuy()
            self.catalog.append(CatInfo(cat_id, name, int(info.rarity or 0), info.is_obtainable()))
        self.progress(f"캐릭터 {total}개 로드 완료")

    def get_stats(self, cat_id: int, form_index: int = 0) -> dict[str, int]:
        assert self.packs is not None
        cat = tbcml.Cat(cat_id)
        if not cat.read(self.packs, read_anim=False):
            raise ValueError("캐릭터 데이터를 읽을 수 없습니다.")
        form = cat.get_form(form_index)
        if form is None:
            raise ValueError("첫 진화 형태가 없습니다.")
        return {key: int(getattr(form.get_stats(), key) or 0) for key in FIELDS}

    def get_abilities(self, cat_id: int, form_index: int = 0) -> dict[str, int | bool]:
        assert self.packs is not None
        cat = tbcml.Cat(cat_id)
        if not cat.read(self.packs, read_anim=False):
            raise ValueError("캐릭터 데이터를 읽을 수 없습니다.")
        form = cat.get_form(form_index)
        if form is None:
            raise ValueError("진화 형태가 없습니다.")
        stats = form.get_stats()
        return {
            ability.key: bool(getattr(stats, ability.key)) if ability.kind == "bool"
            else int(getattr(stats, ability.key) or 0)
            for ability in ABILITIES
        }

    def vacant_ids(self) -> list[int]:
        used = {c.destination_id for c in self.changes if c.is_clone}
        # Reserve only the six empty tail slots observed in KR 16.0.0.
        return [x.cat_id for x in self.catalog if 880 <= x.cat_id <= 885
                and not x.available and not x.name and x.cat_id not in used]

    def add_change(self, change: Change) -> None:
        if change.is_clone and change.destination_id not in self.vacant_ids():
            raise ValueError("이 슬롯은 새 캐릭터에 사용할 수 없습니다.")
        if not change.name and not change.stats and not change.abilities:
            raise ValueError("변경할 이름 또는 능력치를 입력하세요.")
        if any(k not in FIELDS or v < 0 for k, v in change.stats.items()):
            raise ValueError("스탯 값이 올바르지 않습니다.")
        if change.stats.get("hp", 1) == 0:
            raise ValueError("체력은 1 이상이어야 합니다.")
        for key, value in change.abilities.items():
            ability = ABILITY_BY_KEY.get(key)
            if ability is None:
                raise ValueError(f"지원하지 않는 능력: {key}")
            if ability.kind == "bool":
                if not isinstance(value, bool):
                    raise ValueError(f"{ability.label}: 켜짐/꺼짐 값이 필요합니다.")
            elif not isinstance(value, int) or not ability.low <= value <= ability.high:
                raise ValueError(f"{ability.label}: 값은 {ability.low}–{ability.high} 사이여야 합니다.")
        # A positive chance with level 0 does not create a visible wave/surge.
        if change.abilities.get("wave_prob", 0) > 0 and change.abilities.get("wave_level") == 0:
            change.abilities["wave_level"] = 1
        if change.abilities.get("surge_prob", 0) > 0 and change.abilities.get("surge_level") == 0:
            change.abilities["surge_level"] = 1
        self.changes = [c for c in self.changes if (c.destination_id, c.form_index) !=
                        (change.destination_id, change.form_index)]
        self.changes.append(change)

    def _ensure_visuals(self, source_id: int) -> None:
        assert self.apk is not None and self.packs is not None
        def present() -> bool:
            stat_csv = tbcml.Cat.get_stats_csv(self.packs, source_id)[1]
            count = min(4, len(stat_csv.lines)) if stat_csv else 1
            for form in "fcsu"[:count]:
                for name in (f"{source_id:03d}_{form}.png",
                             f"udi{source_id:03d}_{form}.png",
                             f"uni{source_id:03d}_{form}00.png"):
                    if self.packs.find_file(name) is None:
                        return False
            return True
        if present():
            return
        handler = tbcml.ServerFileHandler(self.apk, None)
        cat = tbcml.Cat(source_id)
        cat.read_unit_buy_csv(self.packs.get_csv("unitbuy.csv"))
        version = int(cat.get_unitbuy().game_version or 0) * 100
        order = sorted(range(len(handler.tsv_paths)), key=lambda i: abs(handler.get_game_version(i) - version))
        if version == 0:
            order = [1] + [i for i in order if i != 1]
        for index in order:
            self.progress(f"캐릭터 {source_id} 그래픽 다운로드 중: {index + 1}/{len(order)}")
            try:
                handler.extract(index)
            except Exception:
                continue
            self.packs = self.apk.get_game_packs()
            if present():
                return
        raise RuntimeError(f"캐릭터 {source_id} 그래픽을 받지 못했습니다. 인터넷 연결을 확인하세요.")

    def _apply(self, change: Change) -> None:
        assert self.packs is not None
        cat = tbcml.Cat(change.source_id)
        if not cat.read(self.packs, read_anim=change.is_clone):
            raise RuntimeError(f"캐릭터 {change.source_id} 데이터를 읽지 못했습니다.")
        if change.is_clone:
            cat.set_cat_id(change.destination_id)
            buy = cat.get_unitbuy()
            buy.stage_unlock = 0
            buy.unlock_source = 0
            buy.purchase_cost = 0
            buy.game_version = 0
            buy.position_order = change.destination_id * 10
            buy.set_obtainable(True)
            cat.get_nyanko_picture_book().is_displayed_in_cat_guide = True
        form = cat.get_form(change.form_index)
        if form is None:
            raise RuntimeError("첫 진화 형태가 없습니다.")
        if change.name:
            form.name = change.name
            if change.is_clone and cat.forms:
                for other in cat.forms.values():
                    if other is not form:
                        other.name = change.name
        for key, value in change.stats.items():
            setattr(form.get_stats(), key, value)
        for key, value in change.abilities.items():
            setattr(form.get_stats(), key, value)
        if change.is_clone:
            cat.apply_game_data(self.packs)
        else:
            stat_name, stat_csv = tbcml.Cat.get_stats_csv(self.packs, change.destination_id)
            if stat_csv is None:
                raise RuntimeError(f"{stat_name}이 없습니다.")
            form.get_stats().apply_csv(form.form_type, stat_csv)
            self.packs.set_csv(stat_name, stat_csv)
            if change.name:
                name, csv = tbcml.Cat.get_name_csv(self.packs, change.destination_id)
                if csv is None:
                    raise RuntimeError(f"{name}이 없습니다.")
                form.apply_name_desc(csv)
                self.packs.set_csv(name, csv)

    def export(self, destination: Path) -> Path:
        if not self.changes and not self.shop_enabled and not self.gacha_enabled:
            raise ValueError("적용할 변경 사항이 없습니다.")
        assert self.apk is not None and self.packs is not None
        destination = Path(destination).resolve()
        destination.parent.mkdir(parents=True, exist_ok=True)
        for c in self.changes:
            if c.is_clone:
                self._ensure_visuals(c.source_id)
        for c in self.changes:
            self.progress(f"캐릭터 {c.destination_id} 적용 중")
            self._apply(c)
        assert self.shop is not None
        if self.shop_enabled:
            self.progress("울트라 하이퍼 상점 구성 중")
            self.shop.apply(self.packs)
        else:
            self.shop.restore(self.packs)
        assert self.gacha is not None
        if self.gacha_enabled:
            self.progress("티켓 뽑기 항목 구성 중")
            ticket_ids = {offer.item_id for offer in self.shop.offers if offer.art == "ticket"}
            self.gacha.apply(self.packs, ticket_ids)
        else:
            self.gacha.restore(self.packs)
        unsigned = self.work / "unsigned.apk"
        self.progress("게임 데이터 암호화 및 APK 구성 중")
        result = self.apk.load_packs_into_game(self.packs,
            copy_path=tbcml.Path(str(unsigned)), use_apktool=False, sign=False, zip_align=False)
        if not result or not unsigned.exists():
            raise RuntimeError(str(getattr(result, "error", "APK 구성 실패")))
        self.progress("APK 정렬 및 서명 중")
        zipalign, apksigner, keytool = tool_paths()
        aligned = self.work / "aligned.apk"
        run([str(zipalign), "-P", "16", "-f", "4", str(unsigned), str(aligned)])
        key = Path.home() / "AppData/Local/BattleCatsUnitStudio/signing.jks"
        key.parent.mkdir(parents=True, exist_ok=True)
        password = "BattleCatsUnitStudio-Local-Key"
        if not key.exists():
            run([str(keytool), "-genkeypair", "-keystore", str(key), "-alias", "bcunit",
                 "-keyalg", "RSA", "-keysize", "3072", "-validity", "10000",
                 "-storepass", password, "-keypass", password,
                 "-dname", "CN=Battle Cats Unit Studio, O=Local"])
        run([str(apksigner), "sign", "--ks", str(key), "--ks-key-alias", "bcunit",
             "--ks-pass", f"pass:{password}", "--key-pass", f"pass:{password}",
             "--out", str(destination), str(aligned)])
        run([str(apksigner), "verify", "--verbose", str(destination)])
        self.progress("완료")
        return destination


def pull_installed(adb: Path, destination: Path, progress: Progress = lambda _: None) -> Path:
    result = run([str(adb), "shell", "pm", "path", PACKAGE])
    paths = [s.removeprefix("package:").strip() for s in result.splitlines() if s.startswith("package:")]
    if not paths:
        raise RuntimeError("휴대폰에서 한국판 냥코대전쟁을 찾지 못했습니다.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    if len(paths) == 1:
        single = destination.with_suffix(".apk")
        progress("설치 APK 가져오는 중")
        run([str(adb), "pull", paths[0], str(single)])
        return single
    with TemporaryDirectory(prefix="bcpull-") as tmp:
        pulled = []
        for i, remote in enumerate(paths):
            local = Path(tmp) / ("base.apk" if remote.endswith("/base.apk") else Path(remote).name)
            progress(f"설치 APK 가져오는 중 ({i + 1}/{len(paths)})")
            run([str(adb), "pull", remote, str(local)])
            pulled.append(local)
        with zipfile.ZipFile(destination, "w") as out:
            for file in pulled:
                out.write(file, file.name)
    return destination

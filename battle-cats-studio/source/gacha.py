"""Expose ticket capsule banners only where a local reward pool exists."""

from __future__ import annotations

from copy import deepcopy

import tbcml


OPTION_FILES = (
    "GatyaData_Option_SetE.tsv",
    "GatyaData_Option_SetN.tsv",
    "GatyaData_Option_SetR.tsv",
)
MARKER = "kixha_ticket_banner_rows"


class GachaComposer:
    def __init__(self, packs: tbcml.GamePacks):
        self.original = {name: deepcopy(packs.get_csv(name, "\t")) for name in OPTION_FILES}
        if any(csv is None for csv in self.original.values()):
            raise ValueError("뽑기 항목 설정이 없습니다.")
        words = packs.get_csv("localizable.tsv", "\t")
        if words is None:
            raise ValueError("뽑기 항목 복원 정보를 읽을 수 없습니다.")
        self.own_rows: dict[str, set[int]] = {name: set() for name in OPTION_FILES}
        for row in words.lines:
            if row and row[0] == MARKER and len(row) > 1:
                for part in row[1].split(";"):
                    if not part:
                        continue
                    name, indexes = part.split(":", 1)
                    if name in self.own_rows:
                        self.own_rows[name].update(int(x) for x in indexes.split(",") if x)
        for name, indexes in self.own_rows.items():
            for index in indexes:
                if 0 <= index < len(self.original[name].lines):
                    self.original[name].lines[index][1] = "0"

    def restore(self, packs: tbcml.GamePacks) -> None:
        for name, csv in self.original.items():
            packs.set_csv(name, deepcopy(csv))
        words = packs.get_csv("localizable.tsv", "\t")
        words.lines = [row for row in words.lines if not row or row[0] != MARKER]
        packs.set_csv("localizable.tsv", words)

    def apply(self, packs: tbcml.GamePacks, ticket_ids: set[int]) -> int:
        self.restore(packs)
        newly_enabled: dict[str, list[int]] = {name: [] for name in OPTION_FILES}
        for name, original in self.original.items():
            csv = deepcopy(original)
            kind = name.removeprefix("GatyaData_Option_Set").removesuffix(".tsv")
            pool = packs.get_csv(f"GatyaDataSet{kind}1.csv")
            def has_rewards(index: int) -> bool:
                if pool is None:
                    return False
                row = csv.lines[index]
                try:
                    pool_index = int(row[0])
                except (ValueError, IndexError):
                    return False
                return (0 <= pool_index < len(pool.lines) and
                    any(value not in ("", "-1") for value in pool.lines[pool_index]))
            for ticket_id in ticket_ids:
                matching = [i for i, row in enumerate(csv.lines[1:], 1)
                    if len(row) > 2 and row[2] == str(ticket_id) and has_rewards(i)]
                if matching and not any(csv.lines[i][1] == "1" for i in matching):
                    # Keep one representative capsule per ticket kind rather than
                    # presenting hundreds of expired event banners at once.
                    csv.lines[matching[0]][1] = "1"
                    newly_enabled[name].append(matching[0])
            packs.set_csv(name, csv)
        marker = ";".join(name + ":" + ",".join(str(i) for i in indexes)
            for name, indexes in newly_enabled.items() if indexes)
        if marker:
            words = packs.get_csv("localizable.tsv", "\t")
            words.lines.append([MARKER, marker])
            packs.set_csv("localizable.tsv", words)
        return sum(map(len, newly_enabled.values()))

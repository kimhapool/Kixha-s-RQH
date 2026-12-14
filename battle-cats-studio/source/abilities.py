"""Editable Battle Cats 16.0.0 unit abilities.

Values use the game's native units: percentages for chances and frames for time.
The icon glyphs are original UI symbols, not copied game artwork.
"""

from __future__ import annotations

from dataclasses import dataclass


@dataclass(frozen=True)
class Ability:
    key: str
    label: str
    group: str
    glyph: str
    kind: str = "bool"
    low: int = 0
    high: int = 999999
    unit: str = ""


def a(key, label, group, glyph, kind="bool", low=0, high=999999, unit=""):
    return Ability(key, label, group, glyph, kind, low, high, unit)


ABILITIES = (
    a("target_red", "빨간 적", "대상 속성", "R"),
    a("target_floating", "떠있는 적", "대상 속성", "F"),
    a("target_black", "검은 적", "대상 속성", "B"),
    a("target_metal", "메탈 적", "대상 속성", "M"),
    a("target_traitless", "무속성 적", "대상 속성", "N"),
    a("target_angel", "천사", "대상 속성", "A"),
    a("target_alien", "에이리언", "대상 속성", "L"),
    a("target_zombie", "좀비", "대상 속성", "Z"),
    a("target_relic", "고대종", "대상 속성", "O"),
    a("target_aku", "악마", "대상 속성", "D"),
    a("target_witch", "마녀", "대상 속성", "W"),
    a("target_eva", "에바 천사", "대상 속성", "E"),
    a("area_attack", "범위 공격", "전투 특성", "◎"),
    a("strong", "엄청 강하다", "전투 특성", "✦"),
    a("resistant", "맷집이 좋다", "전투 특성", "◇"),
    a("massive_damage", "초 데미지", "전투 특성", "✧"),
    a("insane_damage", "극 데미지", "전투 특성", "✹"),
    a("insanely_tough", "초 맷집", "전투 특성", "▣"),
    a("attacks_only", "특정 속성만 공격", "전투 특성", "⊙"),
    a("extra_money", "돈 2배", "전투 특성", "$"),
    a("base_destroyer", "성 파괴", "전투 특성", "▰"),
    a("is_metal", "메탈", "전투 특성", "M"),
    a("zombie_killer", "좀비 킬러", "전투 특성", "Z"),
    a("soul_strike", "영혼 공격", "전투 특성", "✝"),
    a("witch_killer", "마녀 킬러", "전투 특성", "W"),
    a("eva_killer", "에바 킬러", "전투 특성", "E"),
    a("collossus_slayer", "초생명체 특효", "전투 특성", "C"),
    a("behemoth_slayer", "초수 특효", "전투 특성", "B"),
    a("sage_slayer", "초현자 특효", "전투 특성", "S"),
    a("wave_blocker", "파동 스토퍼", "전투 특성", "≈"),
    a("counter_surge", "열파 반사", "전투 특성", "↶"),
    a("knockback_prob", "밀치기 확률", "공격 효과", "↠", "percent", 0, 100, "%"),
    a("freeze_prob", "멈추기 확률", "공격 효과", "❄", "percent", 0, 100, "%"),
    a("freeze_duration", "멈추기 지속", "공격 효과", "❄", "frames", 0, 30000, "f"),
    a("slow_prob", "느리게 확률", "공격 효과", "◷", "percent", 0, 100, "%"),
    a("slow_duration", "느리게 지속", "공격 효과", "◷", "frames", 0, 30000, "f"),
    a("crit_prob", "크리티컬 확률", "공격 효과", "✸", "percent", 0, 100, "%"),
    a("wave_prob", "파동 확률", "공격 효과", "〰", "percent", 0, 100, "%"),
    a("wave_level", "파동 레벨", "공격 효과", "〰", "number", 0, 100),
    a("wave_is_mini", "소파동", "공격 효과", "〰"),
    a("weaken_prob", "공격력 다운 확률", "공격 효과", "↓", "percent", 0, 100, "%"),
    a("weaken_duration", "공격력 다운 지속", "공격 효과", "↓", "frames", 0, 30000, "f"),
    a("weaken_percentage", "공격력 다운 수치", "공격 효과", "↓", "percent", 0, 100, "%"),
    a("strengthen_hp_start_percentage", "공격력 업 발동 체력", "공격 효과", "↑", "percent", 0, 100, "%"),
    a("strengthen_hp_boost_percentage", "공격력 업 증가", "공격 효과", "↑", "percent", 0, 10000, "%"),
    a("lethal_strike_prob", "살아남기 확률", "공격 효과", "♥", "percent", 0, 100, "%"),
    a("barrier_break_prob", "배리어 브레이커", "공격 효과", "⬡", "percent", 0, 100, "%"),
    a("shield_pierce_prob", "악마 실드 관통", "공격 효과", "◇", "percent", 0, 100, "%"),
    a("warp_prob", "워프 확률", "공격 효과", "↝", "percent", 0, 100, "%"),
    a("warp_duration", "워프 지속", "공격 효과", "↝", "frames", 0, 30000, "f"),
    a("warp_min_range", "워프 최소 거리", "공격 효과", "↝", "distance", -10000, 10000),
    a("warp_max_range", "워프 최대 거리", "공격 효과", "↝", "distance", -10000, 10000),
    a("savage_blow_prob", "혼신의 일격 확률", "공격 효과", "✹", "percent", 0, 100, "%"),
    a("savage_blow_damage_addition", "혼신의 일격 추가 피해", "공격 효과", "✹", "percent", 0, 10000, "%"),
    a("dodge_prob", "공격 무효 확률", "공격 효과", "◌", "percent", 0, 100, "%"),
    a("dodge_duration", "공격 무효 지속", "공격 효과", "◌", "frames", 0, 30000, "f"),
    a("surge_prob", "열파 확률", "공격 효과", "✺", "percent", 0, 100, "%"),
    a("surge_start", "열파 시작 거리", "공격 효과", "✺", "distance", -10000, 10000),
    a("surge_range", "열파 범위", "공격 효과", "✺", "distance", 0, 10000),
    a("surge_level", "열파 레벨", "공격 효과", "✺", "number", 0, 100),
    a("surge_is_mini", "소열파", "공격 효과", "✺"),
    a("curse_prob", "고대의 저주 확률", "공격 효과", "☷", "percent", 0, 100, "%"),
    a("curse_duration", "고대의 저주 지속", "공격 효과", "☷", "frames", 0, 30000, "f"),
    a("behemoth_dodge_prob", "초수 공격 회피 확률", "공격 효과", "B", "percent", 0, 100, "%"),
    a("behemoth_dodge_duration", "초수 공격 회피 지속", "공격 효과", "B", "frames", 0, 30000, "f"),
    a("metal_killer", "메탈 킬러 피해율", "공격 효과", "M", "percent", 0, 100, "%"),
    a("explosion_chance", "폭파 확률", "공격 효과", "✷", "percent", 0, 100, "%"),
    a("explosion_start", "폭파 시작 거리", "공격 효과", "✷", "distance", -10000, 10000),
    a("explosion_range", "폭파 범위", "공격 효과", "✷", "distance", 0, 10000),
    a("wave_immunity", "파동 무효", "내성·무효", "〰"),
    a("knockback_immunity", "밀치기 무효", "내성·무효", "↠"),
    a("freeze_immunity", "멈추기 무효", "내성·무효", "❄"),
    a("slow_immunity", "느리게 무효", "내성·무효", "◷"),
    a("weaken_immunity", "공격력 다운 무효", "내성·무효", "↓"),
    a("toxic_immunity", "독 무효", "내성·무효", "☠"),
    a("surge_immunity", "열파 무효", "내성·무효", "✺"),
    a("curse_immunity", "고대의 저주 무효", "내성·무효", "☷"),
    a("explosion_immunity", "폭파 무효", "내성·무효", "✷"),
    a("warp_blocker", "워프 무효", "내성·무효", "↝"),
    a("attack_1_use_ability", "첫 공격 능력 적용", "공격별 설정", "1"),
    a("attack_2_use_ability", "두 번째 공격 능력 적용", "공격별 설정", "2"),
    a("attack_3_use_ability", "세 번째 공격 능력 적용", "공격별 설정", "3"),
)

ABILITY_BY_KEY = {entry.key: entry for entry in ABILITIES}

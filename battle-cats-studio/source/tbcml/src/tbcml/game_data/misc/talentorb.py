from __future__ import annotations
import tbcml
import enum
from marshmallow_dataclass import dataclass


class TalentOrbType(enum.Enum):
    ATTACK = 0
    DEFENSE = 5
    DEFENSE_METAL = 0
    STRONG = 65
    MASSIVEDAMAGE = 70
    RESIST = 75

    RED_ATTACK = 0
    RED_DEFENSE = 5
    FLOATING_ATTACK = 10
    FLOATING_DEFENSE = 15
    BLACK_ATTACK = 20
    BLACK_DEFENSE = 25
    METAL_DEFENSE = 30
    ANGEL_ATTACK = 35
    ANGEL_DEFENSE = 40
    ALIEN_ATTACK = 45
    ALIEN_DEFENSE = 50
    ZOMBIE_ATTACK = 55
    ZOMBIE_DEFENSE = 60
    RED_STRONG = 65
    RED_MASSIVEDAMAGE = 70
    RED_RESIST = 75
    FLOATING_STRONG = 80
    FLOATING_MASSIVEDAMAGE = 85
    FLOATING_RESIST = 90
    BLACK_STRONG = 95
    BLACK_MASSIVEDAMAGE = 100
    BLACK_RESIST = 105
    ANGEL_STRONG = 110
    ANGEL_MASSIVEDAMAGE = 115
    ANGEL_RESIST = 120
    ALIEN_STRONG = 125
    ALIEN_MASSIVEDAMAGE = 130
    ALIEN_RESIST = 135
    ZOMBIE_STRONG = 140
    ZOMBIE_MASSIVEDAMAGE = 145
    ZOMBIE_RESIST = 150
    AKU_ATTACK = 155
    AKU_DEFENSE = 160
    AKU_STRONG = 165
    AKU_MASSIVEDAMAGE = 170
    AKU_RESIST = 175
    RELIC_ATTACK = 180
    RELIC_DEFENSE = 185
    RELIC_STRONG = 190
    RELIC_MASSIVEDAMAGE = 195
    RELIC_RESIST = 200
    DEATH_MINI_SURGE = 205
    RESIST_WAVE = 210
    CASH_BACK = 215
    RESIST_KNOCKBACK = 220
    SOL_BUFF = 225
    COLOSSUS_SLAYER = 230
    CAT_CANNON_CHARGE = 235
    RESIST_TOXIC = 240
    DODGE_ATTACK = 245
    RESIST_SLOW = 250
    RESIST_CURSE = 255
    UL_BUFF = 260
    SINGLE_SURGE_COUNTER = 265
    BERSERKER = 270
    SHORTENED_COOLDOWN = 275
    RESIST_FREEZE = 280
    RESIST_WEAKEN = 285
    COST_DOWN = 290
    RESIST_SURGE = 295


class TalentOrbTrait(enum.Enum):
    RED = 0
    FLOATING = 10
    BLACK = 20
    METAL = 30
    ANGEL = 35
    ALIEN = 45
    ZOMBIE = 55


class TalentOrbGrade(enum.Enum):
    D = 0
    C = 1
    B = 2
    A = 3
    S = 4


@dataclass
class TalentOrb:
    type: TalentOrbType
    grade: TalentOrbGrade

    def get_id(self) -> int:
        return 30000 + self.type.value + self.grade.value

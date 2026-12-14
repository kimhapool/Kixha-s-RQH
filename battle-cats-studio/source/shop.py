"""Ultra Hyper Shop data and artwork for the Korean 16.0.0 item shop."""

from __future__ import annotations

from copy import deepcopy
from dataclasses import dataclass
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageFilter
import tbcml


@dataclass(frozen=True)
class Offer:
    item_id: int
    name: str
    category: int
    count: int
    price: int
    art: str


TICKET_STOCK = 999_999

ORIGINAL_SHOP_ROWS = (
    (0, 9, 50, 1, 1), (1, 2, 90, 1, 1), (2, 7, 150, 1, 1),
    (3, 20, 180, 1, 1), (4, 5, 300, 1, 1), (5, 3, 90, 1, 1),
    (80, 1, 75, 0, 2), (81, 1, 150, 0, 2), (82, 1, 450, 0, 2),
    (83, 1, 900, 0, 2), (84, 1, 1500, 0, 2),
    (55, 3, 30, 1, 3), (56, 3, 80, 1, 3), (57, 3, 150, 1, 3),
    (201, 1, 0, 0, 2),
)


def _font(size: int, bold: bool = False):
    paths = (
        "C:/Windows/Fonts/malgunbd.ttf" if bold else "C:/Windows/Fonts/malgun.ttf",
        "C:/Windows/Fonts/arial.ttf",
    )
    for path in paths:
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            pass
    return ImageFont.load_default()


def _draw_tile(background: Image.Image, icon: Image.Image | None,
               name: str, count: int, art: str) -> Image.Image:
    # Source imagery comes from the game's own item shop and item icons.
    card = background.copy().convert("RGBA").filter(ImageFilter.GaussianBlur(9))
    shade = Image.new("RGBA", card.size, (0, 0, 0, 0))
    overlay = ImageDraw.Draw(shade)
    overlay.rounded_rectangle((5, 6, 305, 106), 8, fill=(255, 255, 255, 205),
                              outline=(42, 42, 42, 235), width=2)
    card = Image.alpha_composite(card, shade)
    d = ImageDraw.Draw(card)
    label = name.replace("＠", "").strip() or "아이템"
    width = 204
    size = 22
    while size > 14 and d.textbbox((0, 0), label, font=_font(size, True), stroke_width=3)[2] > width:
        size -= 1
    if d.textbbox((0, 0), label, font=_font(size, True), stroke_width=3)[2] > width:
        label = label[:12] + "…"
    d.text((14, 17), label, font=_font(size, True), fill="#FFE331",
           stroke_width=3, stroke_fill="#111111")
    subtitle = ("언제든 무료 보충" if art == "ticket" else
                f"+{count:,} XP" if art == "xp" and name == "XP" else f"{count:,}개 획득")
    d.text((16, 73), subtitle, font=_font(17, True), fill="#FFFFFF",
           stroke_width=3, stroke_fill="#141414")
    if icon is not None and icon.width > 1 and icon.height > 1:
        icon = icon.convert("RGBA")
        icon.thumbnail((91, 91), Image.Resampling.LANCZOS)
        card.alpha_composite(icon, (216 + (91 - icon.width) // 2, 11 + (91 - icon.height) // 2))
    return card


class ShopComposer:
    def __init__(self, packs: tbcml.GamePacks):
        self.original = {
            name: deepcopy(packs.get_csv(name, "\t" if name.endswith(".tsv") else ","))
            for name in ("itemShopData.tsv", "item000.imgcut", "localizable.tsv")
        }
        self.original_image = packs.get_img("item000_ko.png")
        if any(csv is None for csv in self.original.values()) or self.original_image is None:
            raise ValueError("상점 원본 데이터 또는 이미지가 없습니다.")
        words = self.original["localizable.tsv"]
        self.already_modded = any(row and row[0] == "shop_category1" and
            len(row) > 1 and row[1] == "울트라 하이퍼 상점" for row in words.lines)
        if self.already_modded:
            self._normalize_own_shop()
        self.offers = self._catalog(packs)

    def _normalize_own_shop(self) -> None:
        shop = self.original["itemShopData.tsv"]
        imgcut = self.original["item000.imgcut"]
        words = self.original["localizable.tsv"]
        if len(shop.lines) < 16 or len(imgcut.lines) < 19:
            raise ValueError("이전 상점 데이터를 복원할 수 없습니다.")
        shop.lines = [shop.lines[0]]
        for index, (item, count, price, draw, category) in enumerate(ORIGINAL_SHOP_ROWS):
            shop.lines.append([
                str(index), str(item), str(count), str(price), str(draw),
                f"shop_category{category}", str(index),
            ])
        imgcut.lines = imgcut.lines[:19]
        imgcut.lines[3][0] = "15"
        for row in words.lines:
            if row and row[0] == "shop_category1":
                row[1] = "배틀 아이템"
            elif row and row[0] == "shop_category3":
                row[1] = "가마토토 탐험대"
        image = self.original_image.image.crop((0, 0, self.original_image.width, 567))
        output = BytesIO()
        image.save(output, format="PNG")
        self.original_image = tbcml.BCImage.from_data(tbcml.Data(output.getvalue()))

    @staticmethod
    def _catalog(packs: tbcml.GamePacks) -> list[Offer]:
        buy = packs.get_csv("Gatyaitembuy.csv")
        names = packs.get_csv("GatyaitemName.csv")
        if buy is None or names is None:
            raise ValueError("게임 아이템 목록이 없습니다.")
        result = []
        active_tickets: set[int] = set()
        for filename in ("GatyaData_Option_SetE.tsv", "GatyaData_Option_SetN.tsv",
                         "GatyaData_Option_SetR.tsv"):
            options = packs.get_csv(filename, "\t")
            if options:
                active_tickets.update(int(row[2]) for row in options.lines[1:]
                    if len(row) > 2 and row[1] == "1" and row[2].isdigit())
        for item_id, raw in enumerate(buy.lines[1:]):
            if len(raw) < 7 or item_id >= len(names.lines):
                continue
            if item_id == 201:
                continue
            try:
                server_id, category = int(raw[5]), int(raw[6])
            except ValueError:
                continue
            name = names.lines[item_id][0].split("|")[0].replace("＠", "").strip()
            if server_id < 0 or not name or name.lower() == "dummy":
                continue
            if item_id == 22:
                art, count = "catfood", 500
            elif item_id in (80, 81, 82, 83, 84, 201) or item_id == 6:
                art, count = "xp", 5000 if item_id == 6 else 100
            else:
                art = {
                    3: "battle", 4: "fruit", 5: "cateye", 6: "catamin",
                    7: "material", 8: "ticket", 10: "ticket",
                }.get(category, "other")
                if "티켓" in name or item_id in (20, 21, 23, 29, 145):
                    art = "ticket"
                elif item_id == 7:
                    art = "np"
                elif item_id == 105:
                    art = "leadership"
                count = TICKET_STOCK if art == "ticket" else 100
            result.append(Offer(item_id, name, category, count, 0, art))
        unique: dict[tuple[str, str], Offer] = {}
        for offer in result:
            key = (offer.art, offer.name) if offer.art == "ticket" else (str(offer.item_id), offer.name)
            previous = unique.get(key)
            if previous is None or (offer.item_id in active_tickets and previous.item_id not in active_tickets):
                unique[key] = offer
        # Put the most useful permanent currencies first; retain every identified item.
        priority = {item_id: i for i, item_id in enumerate(
            (22, 21, 20, 29, 6, 7, 105, 145, 157, 30, 31, 32, 33, 34,
             35, 36, 37, 38, 39, 40, 50, 51, 52, 53, 54))}
        return sorted(unique.values(), key=lambda offer: (priority.get(offer.item_id, 1000), offer.item_id))

    def restore(self, packs: tbcml.GamePacks) -> None:
        for name, csv in self.original.items():
            packs.set_csv(name, deepcopy(csv))
        packs.set_img("item000_ko.png", self.original_image.copy())

    def apply(self, packs: tbcml.GamePacks) -> int:
        shop = deepcopy(self.original["itemShopData.tsv"])
        imgcut = deepcopy(self.original["item000.imgcut"])
        words = deepcopy(self.original["localizable.tsv"])
        if len(shop.lines) < 16 or len(imgcut.lines) < 19:
            raise ValueError("상점 원본 형식이 예상과 다릅니다.")
        # Item 201 is a hard-coded video reward. It still opens the ad action
        # even when its CSV purchase flag and price are changed.
        shop.lines = [shop.lines[0]] + [row for row in shop.lines[1:] if int(row[1]) != 201]
        for row in shop.lines[1:]:
            if len(row) < 7:
                continue
            row[2] = str(TICKET_STOCK if int(row[1]) in (20, 21, 23, 29, 145) else 100)
            row[3] = "0"
            # The original XP offer is an advertisement reward. Price alone does
            # not switch its action to a shop purchase.
            row[4] = "1"
            if int(row[1]) in (55, 56, 57):
                row[5] = "shop_category1"
        existing = {int(row[1]) for row in shop.lines[1:] if len(row) > 1}
        atlas = self.original_image.image.convert("RGBA")
        original_count = len(shop.lines) - 1
        extra = [Offer(int(row[1]), self._item_name(packs, int(row[1])), 0,
                       int(row[2]), 0,
                       "ticket" if int(row[1]) in (20, 21, 23, 29, 145)
                       else "xp" if int(row[1]) in (80, 81, 82, 83, 84)
                       else "battle")
                 for row in shop.lines[1:]]
        extra.extend([Offer(22, "고양이 통조림", 0, 600, 0, "catfood"),
                      Offer(21, "레어 티켓", 0, 100, 0, "pass"),
                      Offer(3, "고양이 CPU", 0, 100, 0, "pass")])
        existing = {int(row[1]) for row in shop.lines[1:] if len(row) > 1}
        extra.extend(offer for offer in self.offers if offer.item_id not in existing)
        rows = (len(extra) + 2) // 3
        canvas = Image.new("RGBA", (atlas.width, atlas.height + rows * 113), (0, 0, 0, 0))
        canvas.paste(atlas, (0, 0))
        card_ids: list[int] = []
        source_tile = {"battle": 0, "ticket": 0, "catfood": 6, "xp": 6,
                       "pass": 9, "fruit": 12, "cateye": 12, "catamin": 11,
                       "material": 12, "np": 6, "leadership": 12, "other": 0}
        def resolve_icon(offer: Offer) -> Image.Image | None:
            icon_asset = packs.get_img(f"gatyaitemD_{offer.item_id:02d}_f.png")
            if icon_asset and icon_asset.width > 1:
                return icon_asset.image.convert("RGBA")
            icon_id = 10 if offer.art == "xp" else offer.item_id
            extra_icon = Path(__file__).resolve().parent / "assets" / "icons" / f"{icon_id}.png"
            if extra_icon.exists():
                with Image.open(extra_icon) as loaded_icon:
                    return loaded_icon.convert("RGBA")
            if offer.art == "ticket":
                ticket = packs.get_img("gatyaitemD_20_f.png")
                if ticket and ticket.width > 1:
                    return ticket.image.convert("RGBA")
            return None
        icons = [resolve_icon(offer) for offer in extra]
        by_name = {offer.name: icon for offer, icon in zip(extra, icons) if icon is not None}
        for index, offer in enumerate(extra):
            x = 1 + (index % 3) * 311
            y = atlas.height + (index // 3) * 113
            original_index = index if index < original_count else source_tile.get(offer.art, 0)
            raw_cut = self.original["item000.imgcut"].lines[4 + original_index]
            bx, by, bw, bh = (int(v) for v in raw_cut[:4])
            background = atlas.crop((bx, by, bx + bw, by + bh))
            icon = icons[index] or by_name.get(offer.name)
            if icon is None and index < original_count and index in (*range(6), 11, 12, 13):
                icon = background.crop((210, 4, 305, 108))
            card = _draw_tile(background, icon, offer.name, offer.count, offer.art)
            canvas.paste(card, (x, y))
            card_ids.append(15 + index)
            imgcut.lines.append([str(x), str(y), "310", "112"])
        imgcut.lines[3][0] = str(15 + len(extra))
        for index, row in enumerate(shop.lines[1:]):
            row[6] = str(card_ids[index])
        for i, (item_id, count) in enumerate(((22, 600), (21, 100), (3, 100))):
            shop.lines.append([
                str(len(shop.lines) - 1), str(item_id), str(count), "0", "1",
                "shop_category3", str(card_ids[original_count + i]),
            ])
        for i, offer in enumerate(self.offers):
            if offer.item_id in existing:
                continue
            shop.lines.append([
                str(len(shop.lines) - 1), str(offer.item_id), str(offer.count),
                str(offer.price), "1", "shop_category1", str(card_ids[original_count + 3 +
                    sum(x.item_id not in existing for x in self.offers[:i])]),
            ])
        # Add a prominently placed 500 Cat Food bundle regardless of original offers.
        if 22 not in existing and not any(int(row[1]) == 22 for row in shop.lines[1:]):
            raise ValueError("500 통조림 상품이 생성되지 않았습니다.")
        for row in words.lines:
            if row and row[0] == "shop_category1":
                row[1] = "울트라 하이퍼 상점"
            if row and row[0] == "shop_category3":
                row[1] = "골드패스 혜택"
        if not any(row and row[0] == "shop_category1" and row[1] == "울트라 하이퍼 상점" for row in words.lines):
            raise ValueError("상점 분류명이 없습니다.")
        output = BytesIO()
        canvas.save(output, format="PNG")
        packs.set_img("item000_ko.png", tbcml.BCImage.from_data(tbcml.Data(output.getvalue())))
        packs.set_csv("item000.imgcut", imgcut)
        packs.set_csv("localizable.tsv", words)
        packs.set_csv("itemShopData.tsv", shop)
        return len(shop.lines) - 1

    @staticmethod
    def _item_name(packs: tbcml.GamePacks, item_id: int) -> str:
        names = packs.get_csv("GatyaitemName.csv")
        return names.lines[item_id][0].split("|")[0].replace("＠", "").strip() if names else str(item_id)

"""Кухонные фартуки: полоса плитки, панелей или стекла на стене от столешницы до навесных шкафов.

Масштаб стен: 64 пикселя на метр, плитка 15 см — 10 пикселей вместе со швом. На листе снизу вверх лежат готовые полосы
на плиту со столом (8 клеток), один стол (6) и одну плиту (2): у каждой свои края, поэтому резать и растягивать их не нужно.
Запуск из корня: python Tools/ArtGeneration/aprons.py [имя ...]"""
import os
import random
import sys
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from styles import rgb
from wallcovers import CELL, mix, shade

APRONS = "Assets/Sprites/Generated/Wallpapers/Aprons"
RUNS = 8, 6, 2
# Низ спрятан за столешницей, её задний край в FLOOR пикселях над низом рисунка. Выше 78 см: от столешницы до шкафов 62 см, остальное за ними
HEIGHT, FLOOR, TILED = 56, 4, 50


class Strip:
    """Одна полоса. Ноль внизу слева, как на стене."""

    def __init__(self, cells):
        self.w = cells * CELL
        self.im = Image.new("RGBA", (self.w, HEIGHT))

    def dot(self, x, y, color, alpha=255):
        if 0 <= x < self.w and 0 <= y < HEIGHT:
            self.im.putpixel((x, HEIGHT - 1 - y), rgb(color) + (alpha,))

    def box(self, x, y, w, h, color, alpha=255):
        for j in range(h):
            for i in range(w):
                self.dot(x + i, y + j, color, alpha)

    def stamp(self, x, y, rows, colors):
        """x, y — левый нижний угол рисунка."""
        for j, row in enumerate(rows[::-1]):
            for i, mark in enumerate(row):
                if mark in colors:
                    self.dot(x + i, y + j, colors[mark])

    def frame(self, left, right, edge, light):
        """Торец: светлая кромка сверху, тёмные края по бокам, справа тонкая тень на обоях."""
        top = FLOOR + TILED
        self.box(left, top, right - left, 1, light)
        for x in (left, right - 1):
            self.box(x, 0, 1, top + 1, edge)
        self.box(right, 0, 1, top, "2b2622", 70)


def fit(strip, pitch):
    """Целые плитки посередине, по краям остаётся место под торец."""
    count = (strip.w - 2) // pitch
    left = (strip.w - count * pitch) // 2
    return count, left


# ---------- Плитка 15 на 15 ----------

FLOWER = ("..pp...",
          ".pdpp..",
          ".ppdp..",
          "..pp.l.",
          "..s.ll.",
          ".ls.l..",
          ".lls...",
          "..s....")
CHERRY = ("...s.ll",
          "...sll.",
          "..s.s..",
          ".s...s.",
          ".s...s.",
          "hpp.hpp",
          "ppp.ppp",
          "pdd.pdd")


def square(name, tile, light, seam, tones, decor=None, colors=None, places=()):
    """Глазурованный кафель. places: на каких плитках рисунок, ряд и место — для каждой ширины свои."""
    def draw(s, cells):
        rnd = random.Random(f"{name}{cells}")
        count, left = fit(s, 10)
        s.box(left - 1, 0, count * 10 + 1, FLOOR + TILED, seam)
        for row in range(-1, TILED // 10):
            for n in range(count):
                x, y = left + n * 10, FLOOR + row * 10
                tone = shade(tile, rnd.choice(tones))
                s.box(x, y, 9, 9, tone)
                s.box(x, y + 8, 9, 1, mix(tone, light, 0.75))
                s.box(x, y, 1, 8, mix(tone, light, 0.35))
                s.box(x, y, 9, 1, shade(tone, 0.96))
                if (row, n) in dict(places).get(cells, ()):
                    s.stamp(x + 1, y, decor, colors)
        s.frame(left - 1, left + count * 10, shade(seam, 0.86), light)
    return draw


# ---------- Кабанчик ----------

def metro(name, tile, light, seam, tones):
    """Плитка 7,5 на 15 вразбежку, с фаской."""
    def draw(s, cells):
        rnd = random.Random(f"{name}{cells}")
        count, left = fit(s, 10)
        right = left + count * 10 - 1
        s.box(left - 1, 0, right - left + 2, FLOOR + TILED, seam)
        for row in range(-1, TILED // 5):
            y = FLOOR + row * 5
            for n in range(-1, count):
                x = left + n * 10 + (5 if row % 2 else 0)
                a, b = max(left, x), min(right, x + 9)
                if a >= b:
                    continue
                tone = shade(tile, rnd.choice(tones))
                s.box(a, y, b - a, 4, tone)
                s.box(a, y + 3, b - a, 1, mix(tone, light, 0.8))
                s.box(a, y, b - a, 1, shade(tone, 0.93))
        s.frame(left - 1, right + 1, shade(seam, 0.86), light)
    return draw


# ---------- Мозаика ----------

def mosaic(name, seam, light, chips):
    """Квадратики 5 см на сетке. Сосед редко того же цвета, но и узора нет."""
    def draw(s, cells):
        rnd = random.Random(f"{name}{cells}")
        count, left = fit(s, 4)
        s.box(left - 1, 0, count * 4 + 1, FLOOR + TILED, seam)
        last = {}
        for row in range(-1, TILED // 4):
            for n in range(count):
                color = rnd.choice([c for c in chips if c != last.get(n)] if rnd.random() < 0.6 else chips)
                last[n] = color
                s.box(left + n * 4, FLOOR + row * 4, 3, 3, color)
                s.box(left + n * 4, FLOOR + row * 4 + 2, 3, 1, shade(color, 1.05))
        s.frame(left - 1, left + count * 4, shade(seam, 0.86), light)
    return draw


# ---------- Плитка 20 на 30 с бордюром ----------

def bordered(name, tile, light, seam, band, pattern):
    """Двухтысячные: крупная плитка лёжа и узкий бордюр над нижним рядом."""
    def draw(s, cells):
        rnd = random.Random(f"{name}{cells}")
        count, left = fit(s, 19)
        width = count * 19 - 1
        s.box(left - 1, 0, width + 2, FLOOR + TILED, seam)
        for y, high in ((-9, 12), (4, 12), (22, 12), (35, 12), (48, 6)):
            for n in range(count):
                x = left + n * 19
                tone = shade(tile, rnd.choice((0.985, 1, 1, 1.015)))
                s.box(x, y, 18, high, tone)
                s.box(x, y + high - 1, 18, 1, mix(tone, light, 0.75))
                s.box(x, y, 18, 1, shade(tone, 0.96))
        for n in range(count):
            x = left + n * 19
            s.box(x, 17, 18, 4, band)
            s.box(x, 20, 18, 1, shade(band, 1.14))
            for i in range(1, 17, 4):
                s.box(x + i, 18, 2, 1, pattern)
                s.dot(x + i + 2, 19, pattern)
        s.frame(left - 1, left + width + 1, shade(seam, 0.86), light)
    return draw


# ---------- Листовые ----------

SPRIG = ("....l..",
         "...sll.",
         ".ll.s..",
         "..lss..",
         "....sll",
         "....sl.",
         ".ll.s..",
         "..lss..",
         "...s...",
         "...s...",
         "..ss...",
         "..s....")


def plastic(name, tile, light, joint, sprig):
    """Панели ПВХ шириной 25 см, сверху и по бокам белый уголок. Бледная веточка не на каждой."""
    def draw(s, cells):
        s.box(0, 0, s.w - 1, FLOOR + TILED, tile)
        for n, x in enumerate(range(0, s.w, 16)):
            s.box(x + 15, 0, 1, FLOOR + TILED, joint)
            s.box(x, 0, 1, FLOOR + TILED, mix(tile, light, 0.6))
            if n % 3 == 1:
                s.stamp(x + 5, 23 if n % 2 else 15, SPRIG, {"l": mix(tile, sprig, 0.5), "s": mix(tile, sprig, 0.75)})
        corner = mix(light, "c2beb6", 0.5)
        s.box(0, FLOOR + TILED - 2, s.w - 1, 2, corner)
        s.box(0, FLOOR + TILED - 3, s.w - 1, 1, shade(tile, 0.88))
        for x in (0, s.w - 3):
            s.box(x, 0, 2, FLOOR + TILED, corner)
        s.frame(0, s.w - 1, shade(joint, 0.9), shade(corner, 1.05))
    return draw


def glass(name, tone, light, edge):
    """Закалённое стекло, крашенное с изнанки: ровный цвет, косой отблеск, стык листов и держатели по углам."""
    def draw(s, cells):
        top = FLOOR + TILED
        s.box(0, 0, s.w - 1, top, tone)
        sheets = [(0, s.w - 1)] if cells < 8 else [(0, 128), (128, s.w - 1)]
        for n, (a, b) in enumerate(sheets):
            # На втором листе отблеск другой: одна узкая полоса ближе к краю
            for x, wide in ((a + (b - a) // 2, 4),) if n else ((a + (b - a) // 4, 9), (a + (b - a) // 4 + 13, 3)):
                for y in range(0, top):
                    s.box(x + y // 2, y, wide, 1, mix(tone, light, 0.22)) if x + y // 2 + wide < b else None
            if b < s.w - 1:
                s.box(b - 1, 0, 1, top, edge)
                s.box(b, 0, 1, top, mix(tone, light, 0.5))
        s.box(0, top - 1, s.w - 1, 1, mix(tone, light, 0.45))
        for a, b in sheets:
            for x in (a + 4, b - 6):
                s.box(x, top - 6, 2, 2, "b0aeab")
                s.box(x, top - 7, 2, 1, shade(tone, 0.8))
        s.frame(0, s.w - 1, edge, light)
    return draw


def stone(name, tone, light, vein, edge):
    """Плита под цвет столешницы, длинная из двух листов. Рисунок лежит внутри гладкого камня: прожилка мягкая, то шире, то гаснет.
    Светлая кромка вдоль неё делает из прожилки трещину."""
    veins = (((-6, 7), (14, 18), (33, 23), (52, 37), (72, 58)), ((33, 23), (50, 20), (66, 11), (82, -5)), ((84, 58), (97, 40), (112, 32), (134, 14)),
             ((124, 49), (150, 37), (166, 23), (189, 16), (209, -5)), ((166, 23), (176, 36), (196, 43), (214, 58)), ((218, -5), (236, 14), (262, 26)))

    def draw(s, cells):
        top = FLOOR + TILED
        s.box(0, 0, s.w - 1, top, tone)
        for n, line in enumerate(veins):
            sheet, way = (0, 128) if n < 3 else (128, 256), 0
            for (x0, y0), (x1, y1) in zip(line, line[1:]):
                steps = max(abs(x1 - x0), abs(y1 - y0))
                for i in range(steps):
                    x, y = round(x0 + (x1 - x0) * i / steps), round(y0 + (y1 - y0) * i / steps)
                    way += 1
                    # Густые, бледные и широкие места чередуются неровными кусками
                    part = (way + n * 9) % 41
                    dark, wide = (0.75, 1) if part < 15 else (0.45, 2) if part < 27 else (0.3, 3) if part < 36 else (0.55, 1)
                    for j in range(wide):
                        if sheet[0] <= x < min(sheet[1], s.w - 1) and 0 <= y + j < top:
                            s.dot(x, y + j, mix(tone, vein, dark if j == 0 else 0.25))
        if cells == 8:
            s.box(128, 0, 1, top, edge)
            s.box(129, 0, 1, top, mix(tone, light, 0.55))
        s.box(0, top - 1, s.w - 1, 1, mix(tone, light, 0.6))
        s.frame(0, s.w - 1, edge, light)
    return draw


ROSE = {"p": "96665f", "d": "7b4c49", "l": "6f7f5c", "s": "66744f"}
BERRY = {"p": "8e4a44", "d": "73383a", "h": "b98a80", "l": "6f7f5c", "s": "6c6a4a"}
PLAIN = (0.985, 1, 1, 1.01)
# Рисунок на редких плитках: ряд от столешницы и номер слева. Соседние не на одной линии
ROSES = {8: ((2, 4), (1, 11), (2, 17), (1, 23)), 6: ((2, 3), (1, 9), (2, 15)), 2: ((1, 2),)}
CHERRIES = {8: ((1, 2), (2, 8), (1, 15), (2, 21)), 6: ((1, 2), (2, 8), (1, 14)), 2: ((1, 3),)}
KINDS = {
    "apron_white": lambda n: square(n, "aaa8a3", "b9b7b3", "8b8883", PLAIN, FLOWER, ROSE, ROSES),
    "apron_beige": lambda n: square(n, "a8977c", "b8a98f", "83745d", (0.95, 0.98, 1, 1, 1.035)),
    "apron_cherry": lambda n: square(n, "aea48f", "bdb4a1", "8c826e", PLAIN, CHERRY, BERRY, CHERRIES),
    "apron_blue": lambda n: square(n, "8399a6", "9db0ba", "b0aea8", (0.96, 1, 1, 1.025)),
    "apron_green": lambda n: square(n, "7f967f", "9aae98", "aeada3", (0.96, 1, 1, 1.025)),
    "apron_metro": lambda n: metro(n, "aeaca8", "bebcb9", "85827e", PLAIN),
    "apron_mosaic": lambda n: mosaic(n, "a89c89", "b9ae9c", ("9a8468", "b0a086", "8a7258", "a8927a", "b5a894", "95826c")),
    "apron_border": lambda n: bordered(n, "b0a590", "bfb5a3", "91866f", "7a5c47", "a98c6c"),
    "apron_plastic": lambda n: plastic(n, "aca89f", "bbb7ae", "95918a", "7d8a72"),
    "apron_glass": lambda n: glass(n, "8b9a90", "c3cbc4", "66746b"),
    "apron_stone": lambda n: stone(n, "a19d98", "b8b5b0", "8a8580", "7b7672"),
}


def draw(name, folder=APRONS):
    sheet = Image.new("RGBA", (RUNS[0] * CELL, HEIGHT * len(RUNS)))
    for i, cells in enumerate(RUNS):
        strip = Strip(cells)
        KINDS[name](name)(strip, cells)
        sheet.paste(strip.im, (0, HEIGHT * (len(RUNS) - 1 - i)))
    sheet.save(f"{folder}/{name}.png")


if __name__ == "__main__":
    os.makedirs(APRONS, exist_ok=True)
    for apron in sys.argv[1:] or KINDS:
        draw(apron)

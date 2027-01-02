"""Пятиэтажка: фасад, плоская крыша, вход в подъезд, лестница и стены внутри. Запуск из корня: python Tools/ArtGeneration/apartments.py"""
import os
import random
import colorsys
from PIL import Image
import guard  # не даёт писать поверх нарисованного
from draw import Canvas, top_px
from solids import Scene, box, post
from styles import WALLPAPERS, wallpaper
from yard import CELL, IRON_TONES, ROOFS, WIDE, finish, shade

# Отделка идёт до самой земли и закрывает плинтус, нарисованный на стене
HEIGHT = 192
CONCRETE_TONES = "35322f", "55524d", "66635d", "77736c", "8a867e", "9c978e"

# ---------- Фасад ----------

# Силикатный кирпич: ряд 7,5 см и длина 25 см — это 5 и 16 пикселей
BRICK_W, BRICK_H, BRICK, MORTAR = 16, 5, "98958c", "86837a"
PLINTH = 46


def bricks(c, rnd, top, bottom, brick=BRICK, mortar=MORTAR):
    """Последний ряд кончается швом: лишние пиксели раздаются рядам, иначе на стыке этажей ряд двоится."""
    w = c.im.width
    courses, extra = divmod(bottom - top, BRICK_H)
    y = top
    for course in range(courses):
        height = BRICK_H + (1 if any(course == courses * (2 * k + 1) // (2 * extra) for k in range(extra)) else 0)
        shift = BRICK_W // 2 if course % 2 else 0
        for x in range(0, w, BRICK_W):
            tone = shade(brick, rnd.choice((0.96, 0.98, 1, 1, 1, 1.02, 1.03)))
            for i in range(BRICK_W):
                for j in range(height):
                    c.dot((x + shift + i) % w, y + j, mortar if i == BRICK_W - 1 or j == height - 1 else tone)
        y += height


def facade():
    rnd = random.Random("silicate")
    w = CELL * WIDE
    lower, upper = Canvas(w, HEIGHT), Canvas(w, HEIGHT)
    bricks(upper, rnd, 0, HEIGHT)
    bricks(lower, rnd, 0, HEIGHT - PLINTH)
    # Цоколь оштукатурен и чуть выступает: сверху видна полка
    top = HEIGHT - PLINTH
    lower.rect(0, top, w - 1, HEIGHT - 1, "6f6c67")
    lower.rect(0, top, w - 1, top + 2, "8b8780")
    lower.rect(0, top + 3, w - 1, top + 3, "4f4c48")
    lower.rect(0, HEIGHT - 9, w - 1, HEIGHT - 1, "65625d")
    # Брызги от земли: граница неровная, у краёв куска сходится
    level = 9
    for x in range(w):
        level += rnd.choice((-1, 0, 0, 0, 1)) if x < w - 6 else (9 > level) - (9 < level)
        level = min(10, max(6, level))
        lower.rect(x, HEIGHT - level, x, HEIGHT - 1, "615e59")
    for canvas, suffix in ((lower, ""), (upper, "_upper")):
        for i in range(WIDE):
            part = canvas.im.crop((i * CELL, 0, (i + 1) * CELL, HEIGHT)).convert("RGB")
            part.save(f"{WALLPAPERS}/facade_silicate{suffix}_{i}.png")
            part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/facade_silicate{suffix}_lintel_{i}.png")


# ---------- Крыша ----------

FELT, FELT_LOW, FELT_HI, TAR = "5f5e5e", "555455", "686766", "4a494b"
# Свес 30 см: столько видно плиты перед стеной и столько торца. По бокам свес до 19 пикселя
LEDGE, FASCIA, SIDE = 17, 13, 19
# Шов в нижних трёх строках клетки
SEAM = 29


def roof():
    """Рубероид полосами в метр: в нижней клетке полосы шов, залитый битумом, верхняя без шва.
    Куски: девять с краями, левый и правый край со швом, потом серединки без шва и со швом: четыре с разной посыпкой и поперечный стык."""
    os.makedirs(f"{ROOFS}/felt", exist_ok=True)
    grits = 4

    def felt(is_seam, is_joint, rnd):
        c = Canvas(CELL, CELL)
        c.rect(0, 0, CELL - 1, CELL - 1, FELT)
        # Крупная посыпка: редкие точки, чуть светлее и темнее
        for _ in range(rnd.randint(3, 10)):
            c.dot(rnd.randrange(CELL), rnd.randrange(CELL), rnd.choice((FELT_LOW, FELT_HI)))
        end = SEAM - 1 if is_seam else CELL - 1
        if is_joint:  # стык рулонов, от шва до шва
            c.rect(14, 0, 14, end, FELT_HI)
            c.rect(15, 0, 16, end, TAR)
        if is_seam:
            c.rect(0, SEAM, CELL - 1, SEAM, FELT_HI)
            c.rect(0, SEAM + 1, CELL - 1, CELL - 1, TAR)
        return c

    rnd = random.Random("felt")
    pieces = []
    places = [(row, column, False) for row in range(3) for column in range(3)] + [(1, 0, True), (1, 2, True)]
    for row, column, is_seam in places:
        c = felt(is_seam, False, rnd)
        x0, x1 = (CELL - SIDE if column == 0 else 0), (SIDE - 1 if column == 2 else CELL - 1)
        y0, y1 = (CELL - LEDGE if row == 2 else 0), (LEDGE + FASCIA - 1 if row == 0 else CELL - 1)
        edge = "8d8a86"
        # Жестяной отлив по краю
        if row == 0:
            c.rect(0, LEDGE - 3, CELL - 1, LEDGE - 1, edge)
            c.rect(0, LEDGE, CELL - 1, LEDGE, "3a3839")
            c.rect(0, LEDGE + 1, CELL - 1, y1, "77736c")
            c.rect(0, y1 - 2, CELL - 1, y1 - 1, "66635d")
            c.rect(0, y1, CELL - 1, y1, "35322f")
        if row == 2:
            c.rect(0, y0, CELL - 1, y0, "3a3839")
            c.rect(0, y0 + 1, CELL - 1, y0 + 3, edge)
        for is_side, a, b, line in ((column == 0, x0 + 1, x0 + 3, x0), (column == 2, x1 - 3, x1 - 1, x1)):
            if is_side:
                c.rect(a, y0 + 1 if row == 2 else 0, b, LEDGE - 1 if row == 0 else CELL - 1, edge)
                c.rect(line, y0, line, y1, "3a3839")
        for y in range(CELL):
            for x in range(CELL):
                if not (x0 <= x <= x1 and y0 <= y <= y1):
                    c.dot(x, y, (0, 0, 0, 0))
        pieces.append(c.im)
    for is_seam in (False, True):
        pieces += [felt(is_seam, v == grits, rnd).im for v in range(grits + 1)]
    for i, im in enumerate(pieces, 1):
        im.save(f"{ROOFS}/felt/felt_roof_{i}.png")


# ---------- Вход в подъезд ----------

def concrete_marks(rnd, x0, x1, d0, d1):
    """Раковины в бетоне на верхней грани."""
    spots = [(rnd.uniform(x0 + 4, x1 - 8), rnd.uniform(d0 + 3, d1 - 3), rnd.uniform(1.5, 4)) for _ in range(9)]

    def mark(x, h, d, n):
        import numpy as np
        out = np.zeros(x.shape)
        for sx, sd, size in spots:
            out[(n[1] > 0.7) & (abs(d - sd) < 0.7) & (x > sx) & (x < sx + size)] = -1
        return out
    return mark


def porch(name="porch_concrete", tiles=4, bars=8):
    """Бетонная площадка глубиной 100 см и ступенька 30 см, каждая по 15 см. Размер и место те же, что у дощатого крыльца. Широкое — для двойных дверей супермаркета."""
    ground, step = 92, 19
    right, mat = tiles * CELL - 1, (tiles * CELL - bars * 5 - 4) // 2
    rnd = random.Random(5)
    c, s = Canvas(tiles * CELL, 96), Scene(tiles * CELL, 96, ground)
    s.add(box(1, right, 0, 20, step, step + 64), CONCRETE_TONES, 0, concrete_marks(rnd, 1, right, step, step + 64))
    s.add(box(1, right, 0, 10, 0, step), CONCRETE_TONES, -0.2, concrete_marks(rnd, 1, right, 0, step))
    # Решётка для грязи у двери, утоплена в бетон
    s.add(box(mat, mat + bars * 5 + 4, 20, 20.4, step + 38, step + 58), ("2b2a2c",) * 6, seam=False)
    for i in range(bars):
        s.add(box(mat + 3.5 + i * 5, mat + 6 + i * 5, 20.4, 20.8, step + 39, step + 57), IRON_TONES, 0, seam=False)
    finish(c, s, name, back=90)


def canopy():
    """Бетонный козырёк 250×110 см на двух трубах. Холст и земля те же, что у деревянного: низ стены на строке 176."""
    reach, wall, thickness = 70, 176, 9
    w, h = 5 * CELL, wall + top_px(70 * 1.56) + 4
    rnd = random.Random(9)
    ground = h - 5
    c, s = Canvas(w, h), Scene(w, h, ground)
    for x in (22, w - 22):
        s.add(post(x, 9, 3.2, 0, 118), IRON_TONES, 0.4)
    s.add(box(6, w - 6, 118, 118 + thickness, 0, reach), CONCRETE_TONES, 0.2, concrete_marks(rnd, 6, w - 6, 0, reach))
    # Верх залит битумом, бетонный край остаётся светлым
    s.add(box(12, w - 12, 118 + thickness, 118 + thickness + 0.6, 6, reach - 5), ("3a3839", "4a494b", "555455", "5f5e5e", "5f5e5e", "686766"), 0, seam=False)
    # Низ плиты — сплошная линия и над стойками, а под ней на стене тень
    for x in (18, w - 26):
        c.rect(x, 117, x + 7, 117, "35322f")
    shadow = Image.new("RGBA", (w, h))
    shadow.paste((0, 0, 0, 80), (7, 118, w - 7, 125))
    shadow.paste((0, 0, 0, 40), (7, 125, w - 7, 130))
    finish(c, s, "canopy_concrete", shadow, back=90, skirt=3)


# ---------- Подъезд ----------

def entrance_wall():
    """Масляная краска до полутора метров, выше побелка."""
    border = 84

    def pixel(x, y):
        if y < border:
            return "a3a199"
        if y < border + 2:
            return "55695f"
        return "74897c" if (x * 7 + y * 3) % 61 else "7b9083"

    wallpaper("entrance_green", pixel)


if __name__ == "__main__":
    facade()
    roof()
    porch()
    porch("porch_supermarket", 6, 20)
    canopy()
    entrance_wall()

"""Дощатые сараи во дворах: стена и двери. Крыши берутся готовые. Запуск из корня: python Tools/ArtGeneration/sheds.py

Двери стоят в проёме, как и все двери, поэтому видна только их передняя сторона."""
import random
import draw
from courtyard import tones
from draw import Canvas
from garages import fit_opening
from worn import shade
from yard import CELL, WALLPAPERS

draw.OUT = "Assets/Sprites/Generated/Street"
WIDE, WALL, HEIGHT = 8, 180, 4 * CELL
# Доски прибиты к двум лагам внутри: гвозди всех досок на двух высотах
RAILS = 34, 138
WIDTHS = 17, 19, 16, 20, 18, 17, 21, 16, 19, 18, 20, 17, 19, 19
GAP = "2b2622"


def grain(c, rnd, x0, x1, y0, y1, tone):
    """Волокна: редкие вертикальные чёрточки, у доски своя светлая кромка слева."""
    c.rect(x0, y0, x0, y1, shade(tone, 1.08))
    for _ in range(rnd.randint(2, 4)):
        x, y, high = rnd.randint(x0 + 3, x1 - 2), rnd.randint(y0 + 2, y1 - 34), rnd.randint(12, 32)
        c.rect(x, y, x, y + high, shade(tone, rnd.choice((0.9, 0.9, 1.06))))


def wall(name, palette):
    """Некрашеные доски до самой земли, цоколя нет. Низ отсырел и потемнел, между досками щели."""
    rnd = random.Random(name)
    w = CELL * WIDE
    assert sum(WIDTHS) == w
    c = Canvas(w, WALL)
    c.rect(0, 0, w - 1, WALL - 1, GAP)
    x, previous = 0, None
    for width in WIDTHS:
        tone = rnd.choice([t for t in palette if t != previous])
        previous = tone
        x1, bottom = x + width - 2, WALL - 1 - rnd.choice((2, 3, 3, 4))
        c.rect(x, 0, x1, bottom, tone)
        grain(c, rnd, x, x1, 0, bottom, tone)
        damp = rnd.randint(9, 15)
        for y in range(bottom - damp, bottom + 1):
            k = 0.9 if y < bottom - damp // 2 else 0.8
            c.rect(x, y, x1, y, shade(tone, k))
        for rail in RAILS:
            for nail in (x + 4, x1 - 3):
                c.dot(nail, rail, "3a322c")
                c.dot(nail, rail + 1, shade(tone, 0.8))
        if rnd.random() < 0.3:  # сучок
            y, a = rnd.randint(50, 120), x + rnd.randint(6, width - 9)
            c.rect(a, y, a + 2, y + 3, shade(tone, 0.8), 1)
            c.rect(a, y + 1, a + 2, y + 2, shade(tone, 0.62))
        x += width
    for i in range(WIDE):
        part = c.im.crop((i * CELL, 0, (i + 1) * CELL, WALL)).convert("RGB")
        part.save(f"{WALLPAPERS}/{name}_{i}.png")
        part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel_{i}.png")


def door(name, base, frame):
    """Дощатая дверь на двух поперечинах, 1 м: петли полосами, накладка с навесным замком."""
    rnd, k, f = random.Random(name), tones(base), tones(frame)
    w = 2 * CELL
    c = Canvas(w, HEIGHT)
    c.rect(0, 0, w - 1, HEIGHT - 1, f[0])
    # Косяки и верхний брус
    for x0, x1 in ((1, 5), (58, 62)):
        c.rect(x0, 1, x1, HEIGHT - 1, f[3])
        c.rect(x0, 1, x0, HEIGHT - 1, f[4])
    c.rect(1, 1, 62, 5, f[3])
    c.rect(1, 1, 62, 1, f[5])
    c.rect(6, 6, 57, HEIGHT - 1, GAP)
    # Пять досок
    x = 7
    for width in (10, 10, 11, 9, 11):
        tone = shade(base, rnd.choice((0.95, 1, 1.05)))
        c.rect(x, 7, x + width - 2, HEIGHT - 4, tone)
        grain(c, rnd, x, x + width - 2, 7, HEIGHT - 4, tone)
        c.rect(x, HEIGHT - 9, x + width - 2, HEIGHT - 4, shade(tone, 0.84))
        x += width
    # Поперечины, сверху у каждой светлая кромка, под ней тень
    for y in (24, 94):
        c.rect(7, y, 56, y, k[5])
        c.rect(7, y + 1, 56, y + 8, k[4])
        c.rect(7, y + 9, 56, y + 9, k[1])
        for nail in (12, 22, 32, 42, 51):
            c.dot(nail, y + 3, GAP)
            c.dot(nail, y + 6, GAP)
        # Петля полосой поверх поперечины
        c.framed(3, y + 2, 30, y + 6, "57534f", "262322")
        c.rect(4, y + 3, 29, y + 3, "76706a")
        for bolt in (11, 19, 27):
            c.dot(bolt, y + 4, "262322")
    # Накладка через косяк и замок
    c.framed(44, 62, 60, 67, "66686b", "2a2a2d")
    c.rect(45, 63, 59, 63, "85878a")
    # Дужка проходит под накладкой
    for a in (51, 55):
        c.rect(a, 68, a + 1, 70, "4a4c50")
    c.framed(50, 70, 57, 79, "8f7a45", "2f2718")
    c.rect(51, 71, 56, 71, "b39c62")
    c.rect(53, 74, 54, 76, "2f2718")
    # Ручка-скоба
    c.framed(46, 48, 49, 58, "76706a", "262322")
    # Порог
    c.rect(0, HEIGHT - 3, w - 1, HEIGHT - 1, f[1])
    c.rect(0, HEIGHT - 3, w - 1, HEIGHT - 3, f[2])
    fit_opening(c, name)


if __name__ == "__main__":
    wall("facade_shed_grey", ("7d766d", "777067", "837b71", "716b63"))
    wall("facade_shed_brown", ("6f5a49", "695545", "756050", "645141"))
    door("shed_door_grey", "857b6e", "6b6259")
    door("shed_door_green", "5d6c55", "6b6259")
    door("shed_door_brown", "70503f", "5e4c3f")

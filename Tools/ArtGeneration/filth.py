"""Грязь на полах: лист для FilthConfig. Запуск из корня: python Tools/ArtGeneration/filth.py

Строки сверху вниз: земля с подошв, следы животных, сор, у каждого вида три ступени. Столбцы — варианты.
Размеры и порядок читает FilthView: менять только вместе с ним. Высоты у грязи нет, поэтому верха у рисунка тоже нет."""
import hashlib
import math
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw

CELL, VARIANTS = 64, 6
MIDDLE = CELL // 2
draw.OUT = "Assets/Sprites/Generated/Ground"

# Сухая земля светлее тёмного дерева и темнее светлой плитки: видна на обоих
FILM, MUD, WET, DRY = (126, 104, 74, 80), (116, 92, 63, 126), (89, 69, 48, 150), (150, 128, 95, 235)
PAW, PAW_SOFT = (74, 57, 41, 180), (100, 80, 57, 120)
DUST, DUST_MID = (148, 140, 127, 72), (136, 127, 113, 112)
CHIP, CHIP_DARK, PLASTER, PLASTER_DARK, CRUMB = (138, 107, 73, 235), (82, 62, 46, 225), (178, 170, 156, 235), (132, 125, 113, 235), (98, 84, 69, 215)
UNDER = (30, 24, 20, 80)


def rnd(*key):
    return int(hashlib.md5(repr(key).encode()).hexdigest()[:8], 16) / 0xffffffff


def noise(x, y, size, *key):
    gx, gy = x / size, y / size
    ix, iy = math.floor(gx), math.floor(gy)
    fx, fy = gx - ix, gy - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = rnd(ix, iy, *key) * (1 - fx) + rnd(ix + 1, iy, *key) * fx
    b = rnd(ix, iy + 1, *key) * (1 - fx) + rnd(ix + 1, iy + 1, *key) * fx
    return a * (1 - fy) + b * fy


def spread(cx, cy, radius, key):
    """Насколько пиксель внутри пятна: к краю сходит на нет, край рвёт шум. Круглое: вытянутые складываются в строки."""
    return [[1 - math.hypot(x + .5 - cx, y + .5 - cy) / radius + (noise(x, y, 9, key) - .5) * .9 + (noise(x, y, 4, key, 1) - .5) * .4 - rim(x, y) for x in range(CELL)] for y in range(CELL)]


def rim(x, y):
    """У края рисунка пятно обязано кончиться само, иначе его обрежет по прямой."""
    edge = 2 + noise(x, y, 6, "rim") * 5 - min(x, y, CELL - 1 - x, CELL - 1 - y)
    return max(0, edge) * .3


def smudges(f, size, key):
    """Мазки внутри пятна f: разбросаны по нему, а не кольцом вокруг середины."""
    return [[noise(x, y, size, key, 2) * .75 + noise(x, y, size / 2, key, 3) * .25 + min(f[y][x], .35) * .6 for x in range(CELL)] for y in range(CELL)]


def tidy(mask, least):
    """Без крошки: куски мельче least пикселей убираются, дырки в пиксель заливаются."""
    seen = set()
    for start in list(mask):
        if start in seen:
            continue
        part, queue = {start}, [start]
        while queue:
            x, y = queue.pop()
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if n in mask and n not in part:
                    part.add(n)
                    queue.append(n)
        seen |= part
        if len(part) < least:
            mask -= part
    for x in range(1, CELL - 1):
        for y in range(1, CELL - 1):
            if all(n in mask for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1))):
                mask.add((x, y))
    return mask


def fill(c, ox, oy, f, limit, tone, least):
    """Тон ложится вместо прежнего, а не поверх: прозрачность не складывается."""
    for x, y in tidy({(x, y) for x in range(1, CELL - 1) for y in range(1, CELL - 1) if f[y][x] > limit}, least):
        c.px[ox + x, oy + y] = tone


def put(c, ox, oy, x, y, tone):
    """x, y — от угла квадрата 48 на 48 посередине рисунка."""
    x, y = x + (CELL - 48) // 2, y + (CELL - 48) // 2
    if 1 <= x < CELL - 1 and 1 <= y < CELL - 1:
        c.px[ox + x, oy + y] = tone


def piece(c, ox, oy, x, y, cells, tone, dark):
    """Крошка или щепка: пара тонов и тонкая тень снизу, чтобы лежала на полу, а не парила."""
    for dx, dy in cells:
        if (dx, dy + 1) not in cells:
            put(c, ox, oy, x + dx, y + dy + 1, UNDER)
    for dx, dy in cells:
        put(c, ox, oy, x + dx, y + dy, dark if (dx, dy + 1) not in cells and len(cells) > 3 else tone)


def blot(c, ox, oy, key, radius, film, *marks):
    """Налёт с мазками. marks — (размер мазка, порог, цвет, меньше скольких пикселей не бывает)."""
    f = spread(MIDDLE + (rnd(key, "x") - .5) * 6, MIDDLE + (rnd(key, "y") - .5) * 6, radius, key)
    fill(c, ox, oy, f, .12, film, 14)
    for size, limit, tone, least in marks:
        inside = smudges(f, size, (key, tone))
        fill(c, ox, oy, [[inside[y][x] if f[y][x] > .16 else 0 for x in range(CELL)] for y in range(CELL)], limit, tone, least)


def dirt(c, ox, oy, level, v):
    key = ("dirt", level, v)
    if level == 0:
        blot(c, ox, oy, key, 15, FILM, (8, .68, MUD, 8))
    elif level == 1:
        blot(c, ox, oy, key, 22, FILM, (9, .62, MUD, 12), (8, .86, WET, 10))
    else:
        blot(c, ox, oy, key, 27, FILM, (11, .52, MUD, 16), (10, .76, WET, 14))
        # Отставшие комочки с подошвы
        for i in range(2):
            x, y = 12 + int(rnd("clod", v, i) * 22), 12 + int(rnd("clod", v, i, 1) * 22)
            piece(c, ox, oy, x, y, {(0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1)}, DRY, WET)


# Отпечаток лапы вверх и вправо: подушечка и три пальца порознь. Остальные два поворота — отражения
PAW_UP = ("..XX..",
          "X.XX.X",
          "X....X",
          "..XX..",
          ".XXXX.",
          ".XXXX.")

# Куда шёл зверь: следы по обе стороны линии хода. x, y, поворот, бледный ли
TRAILS = (
    ((13, 32, 0, 0), (22, 21, 0, 0), (14, 9, 0, 1)), ((9, 15, 1, 0), (20, 24, 1, 0), (32, 16, 1, 1)),
    ((28, 33, 0, 0), (19, 22, 0, 1), (28, 10, 0, 0)), ((34, 15, 3, 0), (22, 24, 3, 0), (10, 16, 3, 1)),
    ((16, 9, 2, 0), (25, 20, 2, 0), (17, 32, 2, 1)), ((29, 34, 0, 1), (20, 23, 0, 0), (29, 11, 0, 0)))


def paw(c, ox, oy, x, y, turn, tone):
    for j, row in enumerate(PAW_UP):
        for i, sign in enumerate(row):
            if sign == "X":
                dx, dy = ((i, j), (5 - j, i), (i, 5 - j), (j, i))[turn]
                put(c, ox, oy, x + dx, y + dy, tone)


def prints(c, ox, oy, level, v):
    key = ("prints", level, v)
    if level == 0:
        blot(c, ox, oy, key, 11, FILM)
    elif level == 1:
        blot(c, ox, oy, key, 20, FILM, (9, .74, MUD, 12))
    else:
        blot(c, ox, oy, key, 25, FILM, (10, .6, MUD, 16), (8, .84, WET, 12))
    for x, y, turn, is_pale in TRAILS[v] + (TRAILS[(v + 1) % VARIANTS][:2] if level == 2 else ()):
        paw(c, ox, oy, x, y, turn, PAW_SOFT if is_pale else PAW)


SPLINTER = {(0, 2), (1, 2), (1, 1), (2, 1), (3, 1), (3, 0), (4, 0), (5, 0)}
LONG = {(0, 0), (1, 0), (2, 0), (2, 1), (3, 1), (4, 1), (5, 1), (6, 2), (7, 2)}
FLAKE = {(1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (3, 1), (1, 2), (2, 2)}
SMALL = {(0, 0), (1, 0), (0, 1), (1, 1)}
GRAIN = {(0, 0), (1, 0)}

# Что валяется: вид крошки и место. Заданы руками, чтобы крупное лежало порознь
SCRAPS = (
    ((FLAKE, 17, 20), (GRAIN, 27, 27), (GRAIN, 30, 18), (SMALL, 23, 33), (SPLINTER, 31, 33), (GRAIN, 12, 29), (LONG, 9, 12), (FLAKE, 35, 24), (GRAIN, 20, 9), (SMALL, 37, 12)),
    ((SPLINTER, 24, 22), (GRAIN, 17, 28), (SMALL, 15, 17), (GRAIN, 33, 29), (FLAKE, 27, 34), (GRAIN, 24, 14), (FLAKE, 9, 24), (LONG, 31, 12), (GRAIN, 37, 21), (SMALL, 13, 36)),
    ((SMALL, 28, 19), (GRAIN, 20, 24), (GRAIN, 31, 30), (FLAKE, 13, 30), (GRAIN, 18, 14), (LONG, 23, 35), (SPLINTER, 33, 23), (FLAKE, 27, 9), (GRAIN, 9, 20), (SMALL, 38, 34)),
    ((GRAIN, 21, 19), (FLAKE, 27, 26), (GRAIN, 16, 27), (SPLINTER, 13, 13), (GRAIN, 34, 17), (SMALL, 20, 34), (FLAKE, 35, 32), (LONG, 27, 10), (SMALL, 9, 25), (GRAIN, 29, 37)),
    ((LONG, 18, 25), (GRAIN, 29, 19), (GRAIN, 21, 17), (SMALL, 32, 31), (GRAIN, 14, 33), (FLAKE, 33, 12), (FLAKE, 10, 17), (SPLINTER, 22, 36), (GRAIN, 38, 23), (SMALL, 22, 9)),
    ((SMALL, 20, 27), (GRAIN, 29, 23), (GRAIN, 24, 16), (LONG, 29, 32), (FLAKE, 12, 20), (GRAIN, 17, 36), (SPLINTER, 32, 13), (SMALL, 10, 31), (FLAKE, 37, 25), (GRAIN, 19, 10)))


def litter(c, ox, oy, level, v):
    key = ("dust", level, v)
    if level == 0:
        blot(c, ox, oy, key, 15, DUST)
    else:
        blot(c, ox, oy, key, (0, 22, 26)[level], DUST, (10, .66, DUST_MID, 16))
    for i, (shape, x, y) in enumerate(SCRAPS[v][:(2, 4, 7)[level]]):
        is_wood = shape in (SPLINTER, LONG)
        tone, dark = (CHIP, CHIP_DARK) if is_wood else (PLASTER, PLASTER_DARK) if shape is FLAKE else (CRUMB, CHIP_DARK)
        piece(c, ox, oy, x, y, shape, tone, dark)


def main():
    c = draw.Canvas(CELL * VARIANTS, CELL * 9)
    for kind, paint in enumerate((dirt, prints, litter)):
        for level in range(3):
            for v in range(VARIANTS):
                paint(c, v * CELL, (kind * 3 + level) * CELL, level, v)
    c.save("filth", flat="грязь на полу толщины не имеет")


if __name__ == "__main__":
    main()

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
FILM, MUD, WET = (126, 104, 74, 80), (116, 92, 63, 118), (89, 69, 48, 136)
PAW, PAW_SOFT = (66, 50, 36, 200), (94, 75, 54, 130)
# Пыль темнее светлой плитки и светлее тёмного дерева, край у неё мягкий
DUST_RIM, DUST, DUST_MID = (132, 124, 112, 42), (126, 118, 106, 84), (109, 101, 89, 132)
CHIP, CRUMB, FLUFF = (80, 61, 46, 215), (88, 74, 60, 190), (154, 145, 131, 110)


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
            if (x, y) not in mask and sum((x + a, y + b) in mask for a in (-2, 0, 2) for b in (-2, 0, 2)) >= 7:
                mask.add((x, y))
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


def piece(c, ox, oy, x, y, cells, tone):
    """Крошка или щепка одним тоном: рисунок отражают, и блик с тенью оказались бы с разных сторон."""
    for dx, dy in cells:
        put(c, ox, oy, x + dx, y + dy, tone)


def blot(c, ox, oy, key, radius, film, *marks):
    """Налёт с мазками. marks — (размер мазка, порог, цвет, меньше скольких пикселей не бывает)."""
    f = spread(MIDDLE + (rnd(key, "x") - .5) * 6, MIDDLE + (rnd(key, "y") - .5) * 6, radius, key)
    fill(c, ox, oy, f, .12, film, 14)
    for size, limit, tone, least in marks:
        inside = smudges(f, size, (key, tone))
        fill(c, ox, oy, [[inside[y][x] if f[y][x] > .16 else 0 for x in range(CELL)] for y in range(CELL)], limit, tone, least)


def dirt(c, ox, oy, level, v):
    # У четвёртого варианта с прежним числом мазок выходил ровной полоской
    key = ("dirt", level, v + (10 if (level, v) == (1, 3) else 0))
    if level == 0:
        blot(c, ox, oy, key, 15, FILM, (9, .68, MUD, 24))
    elif level == 1:
        blot(c, ox, oy, key, 22, FILM, (12, .6, MUD, 40), (13, .78, WET, 60))
    else:
        blot(c, ox, oy, key, 27, FILM, (13, .5, MUD, 50), (14, .72, WET, 70))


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
    ((12, 24, 0, 0), (4, 13, 0, 1)), ((33, 30, 3, 0), (21, 38, 3, 1)),
    ((10, 8, 2, 0), (17, 19, 2, 0), (28, 26, 1, 1)), ((36, 16, 0, 0),))

# На затоптанном месте ещё по два следа там, где пусто
MORE = (
    ((31, 30, 3, 0), (32, 11, 1, 1)), ((11, 32, 0, 1), (33, 31, 1, 0)), ((10, 31, 3, 1), (37, 21, 2, 0)),
    ((8, 20, 0, 0), (17, 7, 2, 1)), ((34, 32, 1, 0), (6, 21, 0, 1)), ((9, 11, 2, 0), (9, 33, 1, 1)))

# Там, где затоптали совсем, целых следов не остаётся
WORN = {1: ((21, 24, 1, 1),), 4: ((16, 11, 2, 1), (29, 27, 2, 1))}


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
        blot(c, ox, oy, key, 20, FILM, (12, .7, MUD, 40))
    else:
        blot(c, ox, oy, key, 25, FILM, (13, .54, MUD, 50))
    for x, y, turn, is_pale in (WORN.get(v) or TRAILS[v] + (MORE[v] if v % 3 == 0 else ())) if level == 2 else TRAILS[v]:
        paw(c, ox, oy, x, y, turn, PAW_SOFT if is_pale else PAW)


SPLINTER = {(0, 2), (1, 2), (1, 1), (2, 1), (3, 1), (3, 0), (4, 0), (5, 0)}
LONG = {(0, 0), (1, 0), (2, 0), (2, 1), (3, 1), (4, 1), (5, 1), (6, 2), (7, 2)}
WAD = {(2, 0), (3, 0), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (1, 3), (2, 3), (3, 3)}
WISP = {(0, 1), (1, 0), (2, 0), (3, 0), (4, 1), (5, 1), (6, 1), (2, 1), (3, 1)}
CRUMBS = {(0, 0), (1, 0), (4, 1), (4, 2), (2, 4), (3, 4), (7, 4), (6, 0)}
FEW = {(0, 1), (1, 1), (4, 0), (3, 3), (4, 3)}

# Сор собран в одну-две кучки, остальное поле пустое. Вид и место, по порядку ступеней
SCRAPS = (
    ((WISP, 20, 22), (CRUMBS, 27, 17), (SPLINTER, 29, 27), (WAD, 12, 31), (FEW, 16, 36)),
    ((SPLINTER, 22, 23), (FEW, 20, 29), (WAD, 29, 15), (WISP, 11, 18), (CRUMBS, 32, 30)),
    ((FEW, 25, 21), (WAD, 19, 25), (LONG, 27, 29), (CRUMBS, 13, 13), (WISP, 9, 20)),
    ((CRUMBS, 20, 20), (SPLINTER, 27, 28), (WISP, 15, 29), (WAD, 31, 13), (FEW, 37, 20)),
    ((WISP, 20, 24), (CRUMBS, 24, 30), (WAD, 14, 16), (SPLINTER, 31, 17), (FEW, 33, 33)),
    ((WAD, 22, 21), (FEW, 29, 26), (SPLINTER, 15, 29), (CRUMBS, 30, 12), (WISP, 9, 14)))


# Сколько соринок в каждом варианте: поровну выходит ровная россыпь
AMOUNTS = (1, 0, 0, 0, 1, 1), (2, 1, 3, 0, 2, 1), (5, 1, 3, 0, 4, 2)


def litter(c, ox, oy, level, v):
    radius = (15, 22, 26)[level]
    key = ("dust", level, v)
    blot(c, ox, oy, key, radius, DUST_RIM)
    f = spread(MIDDLE + (rnd(key, "x") - .5) * 6, MIDDLE + (rnd(key, "y") - .5) * 6, radius, key)
    fill(c, ox, oy, f, .24, DUST, 30)
    if level:
        inside = smudges(f, 13, (key, "mid"))
        fill(c, ox, oy, [[inside[y][x] if f[y][x] > .3 else 0 for x in range(CELL)] for y in range(CELL)], (0, .68, .5)[level], DUST_MID, 60)
    for shape, x, y in SCRAPS[v][:AMOUNTS[level][v]]:
        piece(c, ox, oy, x, y, shape, CHIP if shape in (SPLINTER, LONG) else CRUMB if shape in (CRUMBS, FEW) else FLUFF)


def main():
    c = draw.Canvas(CELL * VARIANTS, CELL * 9)
    for kind, paint in enumerate((dirt, prints, litter)):
        for level in range(3):
            for v in range(VARIANTS):
                paint(c, v * CELL, (kind * 3 + level) * CELL, level, v)
    c.save("filth", flat="грязь на полу толщины не имеет")


if __name__ == "__main__":
    main()

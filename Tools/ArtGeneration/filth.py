"""Грязь на полах: лист для FilthConfig. Запуск из корня: python Tools/ArtGeneration/filth.py

Строки сверху вниз: земля с подошв, следы животных, сор, у каждого вида три ступени. Столбцы — варианты.
Размеры и порядок читает FilthView: менять только вместе с ним. Высоты у грязи нет, поэтому верха у рисунка тоже нет."""
import hashlib
import math
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw

CELL, VARIANTS = 64, 12
MIDDLE = CELL // 2
draw.OUT = "Assets/Sprites/Generated/Ground"

# Сухая земля светлее тёмного дерева и темнее светлой плитки: видна на обоих
FILM, MUD, WET = (128, 103, 70, 94), (116, 92, 63, 118), (89, 69, 48, 136)
PAWS, PAWS_SOFT = ((66, 50, 36, 150), (66, 50, 36, 128), (72, 55, 40, 140)), ((94, 75, 54, 120), (94, 75, 54, 96), (94, 75, 54, 108))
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
    return roughen(mask)


def straight(mask):
    """Самый длинный прямой отрезок края: пиксели вдоль него и шаг внутрь пятна."""
    best = [], (0, 0)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        edge = {(x, y) for x, y in mask if (x + dx, y + dy) not in mask}
        for x, y in edge:
            if (x - abs(dy), y - abs(dx)) in edge:
                continue
            run = []
            while (x, y) in edge:
                run.append((x, y))
                x, y = x + abs(dy), y + abs(dx)
            if (len(run), run) > (len(best[0]), best[0]):
                best = run, (-dx, -dy)
    return best


def roughen(mask, longest=7):
    """Прямых срезов у грязи нет: длинный край надкусывается ступенькой."""
    while True:
        run, (dx, dy) = straight(mask)
        if len(run) <= longest:
            return mask
        middle = len(run) // 2 + int(rnd("bite", run[0], len(run)) * 3) - 1
        for depth, wide in enumerate((3, 2, 1)):
            for x, y in run[middle - wide:middle + wide]:
                mask.discard((x + dx * depth, y + dy * depth))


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


# Варианты, у которых пятно складывалось во что-то узнаваемое: рыбу, полоску, кольцо, звезду
RESOWN = {("dirt", 2, 0): 8, ("dust", 2, 3): 5, ("dirt", 1, 3): 4, ("dirt", 1, 8): 9, ("dirt", 1, 11): 8, ("dirt", 2, 4): 8, ("prints", 2, 9): 7}


def dirt(c, ox, oy, level, v):
    key = ("dirt", level, v + 20 * RESOWN.get(("dirt", level, v), 0))
    if level == 0:
        blot(c, ox, oy, key, 15, FILM, (9, .68, MUD, 24))
    elif level == 1:
        blot(c, ox, oy, key, 22, FILM, (12, .6, MUD, 40), (13, .78, WET, 60))
    else:
        blot(c, ox, oy, key, 27, FILM, (13, .5, MUD, 50), (14, .72, WET, 70))


# Отпечатки лапы вверх: целый, без пальца, смазанный по ходу, одна подушечка. Пальцы от подушечки отдельно
STAMPS = (
    ("..XX..", "X.XX.X", "X....X", "..XX..", ".XXXX.", ".XXXX."),
    ("..XX..", "..XX.X", ".....X", "..XX..", ".XXXX.", "..XXX."),
    (".XX...", "XXX.X.", "XX..XX", ".X.X.X", ".XXXX.", ".XXXX.", "..XX.."),
    ("......", "......", "......", "..XX..", ".XXXX.", "..XXX."))

# Путь зверя в каждом варианте: вправо ли идёт, бледный ли, где начало. В каждом третьем варианте следов нет, только пятно.
# Идёт он одной цепочкой в одну сторону: лапы вразнобой складываются в обои
TRAILS = {0: (False, False, 17, 37), 1: (True, True, 3, 22), 3: (True, False, 4, 16), 5: (False, True, 26, 38),
          6: (True, True, 4, 27), 8: (False, False, 25, 36), 9: (False, True, 14, 38), 11: (True, False, 3, 25)}
STEP, SIDE = 11, 4


def paw(c, ox, oy, x, y, is_right, stamp, tone):
    for j, row in enumerate(STAMPS[stamp]):
        for i, sign in enumerate(row):
            if sign == "X":
                put(c, ox, oy, x + (5 - j if is_right else i), y + (i if is_right else j), tone)


def trail(c, ox, oy, level, v):
    is_right, is_pale, x, y = TRAILS[v]
    for i in range((3, 4, 3)[level]):
        side = SIDE * (i % 2) + int(rnd("side", level, v, i) * 2)
        along = STEP * i + int(rnd("step", level, v, i) * 3) - 1
        stamp = (0, 1, 0, 2, 3 if level else 1, 0)[int(rnd("stamp", level, v, i) * 6)]
        tone = (PAWS_SOFT if is_pale else PAWS)[int(rnd("tone", level, v, i) * 3)]
        paw(c, ox, oy, x + (along if is_right else side), y + (side if is_right else -along), is_right, stamp, tone)


def prints(c, ox, oy, level, v):
    key = ("prints", level, v + 20 * RESOWN.get(("prints", level, v), 0))
    if level == 0 and v in TRAILS:
        blot(c, ox, oy, key, 11, FILM)
    elif level == 0:
        # Без следов это потёртость: несколько мазков с просветами
        f = spread(MIDDLE, MIDDLE, 17, key)
        gap = [[f[y][x] if noise(x, y, 7, key, "gap") > .42 else 0 for x in range(CELL)] for y in range(CELL)]
        fill(c, ox, oy, gap, .16, FILM, 10)
        fill(c, ox, oy, [[noise(x, y, 8, key, "mud") if gap[y][x] > .3 else 0 for x in range(CELL)] for y in range(CELL)], .55, MUD, 10)
    elif level == 1:
        blot(c, ox, oy, key, 20, FILM, (12, .7, MUD, 40))
    else:
        blot(c, ox, oy, key, 25, FILM, (13, .54, MUD, 50))
    if v in TRAILS:
        trail(c, ox, oy, level, v)


SPLINTER = {(0, 2), (1, 2), (1, 1), (2, 1), (3, 1), (3, 0), (4, 0), (5, 0)}
LONG = {(0, 0), (1, 0), (2, 0), (2, 1), (3, 1), (4, 1), (5, 1), (6, 2), (7, 2)}
WAD = {(2, 0), (3, 0), (1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (1, 3), (2, 3), (3, 3)}
WISP = {(0, 1), (1, 0), (2, 0), (3, 0), (4, 1), (5, 1), (6, 1), (2, 1), (3, 1)}
STICK = {(0, 4), (1, 3), (1, 2), (2, 1), (2, 0)}
SHORT = {(0, 0), (1, 0), (2, 1), (3, 1)}
DUSTING = {(0, 0), (3, 1), (3, 2), (1, 3), (6, 2)}
CRUMBS = {(0, 0), (1, 0), (4, 1), (4, 2), (2, 4), (3, 4), (7, 4), (6, 0)}
FEW = {(0, 1), (1, 1), (4, 0), (3, 3), (4, 3)}

# Сор собран в одну-две кучки, остальное поле пустое. Вид и место, по порядку ступеней
SCRAPS = (
    ((WISP, 20, 22), (CRUMBS, 27, 17), (STICK, 29, 27), (WAD, 12, 31), (FEW, 16, 36)),
    ((SHORT, 22, 23), (FEW, 20, 29), (WAD, 29, 15), (WISP, 11, 18), (CRUMBS, 32, 30)),
    ((FEW, 25, 21), (WAD, 19, 25), (LONG, 27, 29), (DUSTING, 13, 13), (WISP, 9, 20)),
    ((CRUMBS, 20, 20), (SPLINTER, 27, 28), (WISP, 15, 29), (WAD, 31, 13), (FEW, 37, 20)),
    ((WISP, 20, 24), (DUSTING, 24, 30), (WAD, 14, 16), (SHORT, 31, 17), (FEW, 33, 33)),
    ((WAD, 22, 21), (FEW, 29, 26), (STICK, 15, 29), (CRUMBS, 30, 12), (WISP, 9, 14)))


# Сколько соринок в каждом варианте: поровну выходит ровная россыпь
AMOUNTS = (1, 0, 0, 0, 1, 1, 0, 0, 1, 0, 0, 1), (2, 1, 3, 0, 2, 1, 0, 2, 1, 1, 0, 2), (5, 1, 3, 0, 4, 2, 1, 4, 0, 2, 1, 3)


def litter(c, ox, oy, level, v):
    radius = (15, 22, 26)[level]
    key = ("dust", level, v + 20 * RESOWN.get(("dust", level, v), 0))
    blot(c, ox, oy, key, radius, DUST_RIM)
    f = spread(MIDDLE + (rnd(key, "x") - .5) * 6, MIDDLE + (rnd(key, "y") - .5) * 6, radius, key)
    fill(c, ox, oy, f, .24, DUST, 30)
    if level:
        inside = smudges(f, 13, (key, "mid"))
        fill(c, ox, oy, [[inside[y][x] if f[y][x] > .3 else 0 for x in range(CELL)] for y in range(CELL)], (0, .68, .5)[level], DUST_MID, 60)
    for shape, x, y in SCRAPS[v % 6][:AMOUNTS[level][v]]:
        if v >= 6:
            # Вторая половина листа: те же соринки легли на другой бок и по другим местам
            x, y, tone_of = 40 - y, x, shape
            shape = {(-b, a) for a, b in shape}
        else:
            tone_of = shape
        piece(c, ox, oy, x, y, shape, CHIP if tone_of in (SPLINTER, LONG, STICK, SHORT) else CRUMB if tone_of in (CRUMBS, FEW, DUSTING) else FLUFF)


def main():
    c = draw.Canvas(CELL * VARIANTS, CELL * 9)
    for kind, paint in enumerate((dirt, prints, litter)):
        for level in range(3):
            for v in range(VARIANTS):
                paint(c, v * CELL, (kind * 3 + level) * CELL, level, v)
    c.save("filth", flat="грязь на полу толщины не имеет")


if __name__ == "__main__":
    main()

"""Приглушённая зелень под новую землю: копии дерева и куста художника. Оригиналы только читаются.

Половина деревьев с побелкой: так выглядят дворы Жуковского (Tools/CityReference/README.md)."""
import math
import os
import random
from PIL import Image
import guard

DRAWN = os.path.join(guard.ROOT, "Assets/Sprites/Furniture")
OUT = os.path.join(guard.ROOT, guard.GENERATED, "Yard")
LEAVES = {"779c4b": "6f8a4c", "69893c": "617a40", "5b742c": "536834", "506521": "47592b", "4c611e": "43542a", "46591b": "3e4f26", "3d4f16": "37451f",
          "70914a": "69824a", "67833f": "5f7640", "5f7738": "576a39", "5b6f34": "546437", "4d5d29": "47542d", "404e21": "3b4725"}
CHALK = {"32261e": "575046", "43352b": "7b7467", "4b3c31": "8f887a", "554639": "a19a8b", "604f3f": "b0a99a"}
# Побелка до высоты груди. Край кистью: огибает ствол и не ровный
CHALK_TOP, TRUNK_X, TRUNK_HALF = 366, 174, 30
UNEVEN = (0, 1, 1, 3, 2, 0, -1, 0, 2, 3, 1, 0)


def rgb(c):
    return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))


def recolour(im, colors, is_inside=lambda x, y: True):
    table = {rgb(a): rgb(b) for a, b in colors.items()}
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a and (r, g, b) in table and is_inside(x, y):
                px[x, y] = table[r, g, b] + (a,)
    return im


def is_chalked(x, y):
    side = min(1.0, abs(x - TRUNK_X) / TRUNK_HALF)
    return y >= CHALK_TOP + round(9 * (1 - side * side) ** 0.5) + UNEVEN[x // 4 % len(UNEVEN)]


def whitewash(im, height):
    """То же для деревьев из trees.py: height — докуда белят от низа ствола."""
    wood = {rgb(c) for c in CHALK}
    px = im.load()
    trunk = [(x, y) for y in range(im.height) for x in range(im.width) if px[x, y][3] == 255 and px[x, y][:3] in wood]
    low = max(y for _, y in trunk) - 14
    row = [x for x, y in trunk if y == low - height]
    middle, half = sum(row) / len(row), len(row) / 2 + 1

    def is_low(x, y):
        side = min(1.0, abs(x - middle) / half)
        return y >= low - height + round(8 * (1 - side * side) ** 0.5) + UNEVEN[x // 4 % len(UNEVEN)]
    return recolour(im.copy(), CHALK, is_low)


STEP, VARIANTS, PHASES, CELL, WIDTH = 64, 3, 16, 32, 99
LONG = PHASES * CELL
CREST, TOP, MIDDLE, SHADE, UNDER, DEEP = (rgb(c) + (255,) for c in ("768f56", "69824a", "5f7640", "576c3b", "546437", "47542d"))


def lay_teeth(rnd, length, low, high, out):
    """Зубцы листвы, как у куста художника: остриё не посередине, шаг и вылет разные. Концы ряда сходятся."""
    teeth = []
    while len(teeth) < length:
        size = rnd.randint(low, high)
        if length - len(teeth) - size < low:
            size = length - len(teeth)
        reach, tip = rnd.randint(*out), rnd.randint(1, max(1, size - 2))
        teeth += [round(reach * (i / tip if i <= tip else (size - i) / (size - tip))) for i in range(size)]
    return teeth


def lay_strip():
    """Верх стриженой изгороди одной лентой на PHASES клеток, концы ленты сходятся. Куст берёт из неё своё место,
    поэтому у кусков нет ни стыков, ни частого повтора. Как в кроне художника, всё закрыто купами листвы внахлёст."""
    rnd = random.Random(77)
    clumps = []
    for _ in range(9000):
        x, y = rnd.randint(-4, WIDTH + 3), rnd.randint(0, LONG - 1)
        if all(((x - a) / 11) ** 2 + (((y - b + LONG // 2) % LONG - LONG // 2) / 8) ** 2 > 1 for b, a, *_ in clumps):
            clumps.append((y, x, rnd.randint(6, 12), rnd.randint(7, 11), rnd.random(), [lay_teeth(rnd, 40, 3, 6, (1, 4)) for _ in range(3)]))
    tones = {(x, y): SHADE for x in range(WIDTH) for y in range(LONG)}
    for b, a, wide, high, light, (upper, middle, lower) in sorted(((b + k * LONG, *rest) for b, *rest in clumps for k in (-1, 0, 1)), key=lambda m: m[:2]):
        for dx in range(-wide, wide + 1):
            if not 0 <= a + dx < WIDTH:
                continue
            arc, at = (1 - (dx / (wide + 1)) ** 2) ** 0.5, dx + 20
            top, bottom = round(b - high * 0.6 * arc - upper[at] / 2), round(b + high * 0.6 * arc + lower[at] - 1)
            crest = top + round((high * 0.55 * arc if light < 0.7 else 0) + middle[at] - 2)
            for y in range(max(0, top), min(LONG, bottom + 1)):
                left = bottom - y
                tones[a + dx, y] = SHADE if left < 1 else MIDDLE if left < 2 + middle[-at] else CREST if y < crest else TOP
    return tones


def lay_edges():
    """Вылет листвы по обоим краям ленты: крупная волна и зубцы на ней."""
    edges = []
    for side in (0, 1):
        rnd = random.Random(900 + side)
        turns = [(rnd.randint(3, 6), rnd.uniform(0, 6.3)) for _ in range(2)]
        edges.append([max(1, 8 - r - round(1.7 * sum(math.sin(2 * math.pi * k * y / LONG + s) for k, s in turns))) for y, r in enumerate(lay_teeth(rnd, LONG, 4, 9, (2, 4)))])
    return edges


def lay_side(px, start, rows, w, side, shadow, joint=None):
    """Край вдоль экрана: слева светлый, справа тёмный бок и тень на траве."""
    # joint — строка, где лента переходит в торец куста: край за двенадцать строк сходится с его краем, кайма сужается
    def near(y):
        return 0 if joint is None else max(0.0, 1 - abs(y - joint) / 12)

    def get_reach(y):
        here = EDGES[side][(start + y) % LONG]
        return here if not near(y) else round(here + (target - here) * near(y))
    if joint is not None:
        solid = [x for x in range(w) if px[x, joint][3] == 255]
        target = 5 if side else min(8, solid[0])
    for y in rows:
        here = get_reach(y)
        limit = min(here, get_reach(y - 1), get_reach(y + 1))
        rim = (4, 5, 6, 5, 4, 3, 4, 6, 7, 6, 4, 3, 3)[(start + y) // 2 % 13]
        rim = round(rim * (1 - near(y) * (0.6 if side else 0.95)))
        for x in range(0, here + 2 + rim):
            at = w - 2 - x if side else x
            if x < limit:
                # Следующий кусок ложится сверху, двойной тени там быть не должно
                px[at, y] = shadow if side and x >= limit - WIDE and y < STEP else (0, 0, 0, 0)
            elif x <= here:
                px[at, y] = OUTLINE
            elif side:
                px[at, y] = DEEP if x <= here + 1 else UNDER if x <= here + 2 else SHADE
            else:
                px[at, y] = CREST
        if side:
            px[w - 1, y] = (0, 0, 0, 0)


OUTLINE = rgb(LEAVES["4d5d29"]) + (255,)
WIDE = 3
STRIP, EDGES = lay_strip(), lay_edges()
FADE = lay_teeth(random.Random(5), WIDTH, 5, 12, (4, 12))


def lay_corner(px, base, start, w, h, side):
    """Сбоку примыкает ряд поперёк экрана: ниже его верха видна его передняя стенка, а верх этого ряда кончается своим краем."""
    for y in range(26, h):
        here = EDGES[side][(start + y) % LONG] + max(0, 30 - y)
        for x in range(here + 4):
            at = w - 1 - x if side else x
            px[at, y] = base[at, y] if x < here else OUTLINE if x == here else CREST if not side else UNDER if x < here + 2 else SHADE


def join_side(px, w, h, up, shadow):
    """Правый край крайнего куска доводится до того же места, что у средних. Тень сверху нарастает, снизу доходит до тени у земли."""
    last = w - 7
    # Листья по краю выступают по-разному, вверху угол скруглён
    leaves = (0, 1, 1, 2, 2, 1, 0, 0, 1, 1, 0, 1, 2, 3, 2, 1, 0)
    for y in range(14 if up else 0, h if up else 20):
        edge = last - leaves[(y + 5) % len(leaves)] - (0 if up else max(0, 9 - y) // 2)
        solid = [x for x in range(w) if px[x, y][3] == 255]
        if not solid or solid[-1] <= edge:
            continue
        wide = WIDE if up else max(0, min(WIDE, (y - 8) // 4))
        for x in range(edge + 1, w):
            px[x, y] = shadow if x <= last + wide and (up or y >= 12) else (0, 0, 0, 0)
        px[edge, y] = OUTLINE


def hedge(numbers, variant=0, phase=0):
    """Куски изгороди из куста художника. Номер: 8 — выше ещё куст, 4 — ниже, 2 — слева, 1 — справа. С той стороны у куска нет края.
    phase — с какой клетки ленты начинается верх куска, стоящего вдоль экрана."""
    bush = recolour(Image.open(os.path.join(DRAWN, "bush.png")).convert("RGBA"), LEAVES)
    w, h = bush.size
    top = max(bush.crop((12, 12, w - 12, 22)).getcolors(), key=lambda c: c[0])[1]
    shadow = max((c for c in bush.getcolors(1000) if 0 < c[1][3] < 255), key=lambda c: c[0])[1]
    shade = rgb(LEAVES["67833f"]) + (255,)
    start = phase * CELL
    for number in numbers:
        up, down, left, right = number & 8, number & 4, number & 2, number & 1
        rnd = random.Random(number + 16 * variant)
        im = bush.copy()
        px = im.load()
        if left:
            im.paste(im.crop((14, 0, 28, h)), (0, 0))
        if right:
            im.paste(im.crop((w - 28, 0, w - 14, h)), (w - 14, 0))
        if up or down:
            base = im.copy().load()
            # Ряд вдоль экрана: сверху видны бугры, у нижнего куска под ними передняя стенка
            rows = range(0 if up else 20, h if down else 14)
            for y in range(h):
                for x in range(w):
                    if y in rows or px[x, y] == top:
                        tone = STRIP[x, (start + y) % LONG]
                        # У торца и у дальнего края светлые купы гаснут не по линейке, а зубцами
                        is_far = not up and y < 24 + FADE[x] or not down and y > 8 + FADE[x]
                        px[x, y] = TOP if tone == CREST and is_far else tone
            for side in (0, 1):
                if down and (right if side else left):
                    lay_corner(px, base, start, w, h, side)
                elif not (right if side else left):
                    lay_side(px, start, rows, w, side, shadow, 14 if not down else 20 if not up else None)
            if not right and not (up and down):
                join_side(px, w, h, up, shadow)
        else:
            # Отдельные листья и ямки сверху: у каждого куска свои
            for _ in range(3):
                x, y = rnd.randint(14, w - 22), rnd.randint(11, 17)
                for dx, dy in rnd.choice((((0, 0), (1, 1), (2, 2), (3, 1), (4, 1), (5, 0)), ((0, 1), (1, 0), (2, 0), (3, 1)), ((0, 0), (1, 1), (2, 1), (3, 2), (4, 2)))):
                    px[x + dx, y + dy] = shade
        # Соседние куски ложатся встык: полупрозрачная тень иначе удвоилась бы
        for y in range(h):
            for x in range(w):
                if left and x < 2 or right and x >= w - 1:
                    px[x, y] = (0, 0, 0, 0)
        yield im


def fade(im):
    """Стриженый куст темнее и серее деревьев: иначе изгороди частного сектора видны издали ярко-зелёными полосами."""
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 255 and g >= r:
                px[x, y] = round(r * 0.87), round(g * 0.89), round(b * 0.86), a
    return im


ACROSS, ALONG = range(4), range(4, 16)


def main():
    tree = recolour(Image.open(os.path.join(DRAWN, "tree.png")).convert("RGBA"), LEAVES)
    tree.save(os.path.join(OUT, "tree_big_0.png"))
    recolour(tree.copy(), CHALK, is_chalked).save(os.path.join(OUT, "tree_big_1.png"))
    # Порядок в конфиге: одиночные и поперёк экрана, затем все, что тянутся вдоль экрана, по клеткам ленты
    pieces = [im for v in range(VARIANTS) for im in hedge(ACROSS, v)] + [im for phase in range(PHASES) for im in hedge(ALONG, phase, phase)]
    for i, im in enumerate(pieces):
        fade(im).save(os.path.join(OUT, f"bush_{i}.png"))


if __name__ == "__main__":
    main()

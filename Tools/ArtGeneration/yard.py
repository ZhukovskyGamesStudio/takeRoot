"""Улица: крыльцо, козырьки, заборы и всё, что стоит во дворах, крыши других цветов и отделка фасадов.
Запуск из корня: python Tools/ArtGeneration/yard.py

Глубина каждого предмета указана в сантиметрах, верх считает top_px. Правила — в скилле takeroot-pixel-art."""
import colorsys
import glob
import math
import os
import random
import numpy as np
from PIL import Image
import draw
import grass
import firewood
import solids
from draw import SHADOW, Canvas, color, is_in_ellipse, solid, top_px
from solids import Scene, below, both, box, minus, post, rod_d, union
from worn import NAIL, OAK, OAK_HI, OAK_LINE, OAK_LOW, OAK_MID, Paint, plank, plank_down, shade

draw.OUT = "Assets/Sprites/Generated/Yard"
RED_ROOF = "Assets/Sprites/tiles/Roof"
ROOFS = "Assets/Sprites/Generated/Roofs"
WALLPAPERS = "Assets/Sprites/Generated/Wallpapers"
CELL = 32
# Тона для тел из solids: обводка, потом от тёмного к светлому
WOOD_TONES = OAK_LINE, "44301d", "563e24", "6b4b2d", "835e38", "94693f"
RED_TONES = "331b18", "4a2520", "5d2f29", "6d3830", "80493f", "8f5a4d"
IRON_TONES = "262429", "38353a", "4a474c", "5c585d", "706b70", "8a8588"
METAL_HI, METAL, METAL_LOW, METAL_LINE = "8a8588", "6b6669", "4f4b4e", "2f2b2d"
BRICK_TOP, BRICK_HI, BRICK, BRICK_LINE = "a07c6c", "8f6557", "7d5449", "4a302b"


def find(name):
    return Image.open(next(p for p in sorted(glob.glob("Assets/Sprites/**/*.png", recursive=True)) if os.path.basename(p) == name + ".png")).convert("RGBA")


def put(c, im, x, bottom):
    im = im.crop(im.getbbox())
    c.im.alpha_composite(im, (x, bottom + 1 - im.height))


def darken(c, x0, y0, x1, y1, k=0.72):
    """Тень на самом предмете: пиксели темнеют, а не заменяются полупрозрачными, иначе в доске будет дыра."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            r, g, b, a = c.im.getpixel((x, y))
            c.im.putpixel((x, y), (round(r * k), round(g * k), round(b * k), a))
    c.px = c.im.load()


def ground_shadow(size, *spots):
    """Мягкая тень на земле: овалы (cx, cy, rx, ry), вместе ровного тона."""
    c = Canvas(*size)
    solid(c, lambda x, y: any(is_in_ellipse(x, y, *s) for s in spots), SHADOW, lambda x, y: SHADOW)
    return c.im


def finish(c, scene, name, under=None, **options):
    """Рисунок из тел ложится под то, что уже дорисовано рукой на холсте c, а under — ещё ниже, на землю."""
    im = scene.render(**options)
    if under:
        for x in range(im.width):
            for y in range(im.height):
                if im.getpixel((x, y))[3] == 0:
                    im.putpixel((x, y), under.getpixel((x, y)))
    im.alpha_composite(c.im)
    c.im, c.px, c.has_top = im, im.load(), True
    if name:
        c.save(name)
    return im


def row(ground, h, d):
    return round(ground - h - solids.DEPTH * d - 0.5)


def nail(c, ground, x, h, d):
    """Шляпка гвоздя на доске, координаты — как у тел."""
    y = row(ground, h, d)
    c.dot(round(x), y, NAIL)
    c.dot(round(x), y + 1, OAK_LINE)


def fill_holes(c, tone):
    """Закрывает прозрачные точки внутри предмета: в игре сквозь них видна трава."""
    w, h = c.im.size
    outside, stack = set(), [(x, y) for x in range(w) for y in range(h) if x in (0, w - 1) or y in (0, h - 1)]
    while stack:
        p = stack.pop()
        if p in outside or not (0 <= p[0] < w and 0 <= p[1] < h) or c.im.getpixel(p)[3] == 255:
            continue
        outside.add(p)
        stack += [(p[0] + 1, p[1]), (p[0] - 1, p[1]), (p[0], p[1] + 1), (p[0], p[1] - 1)]
    for x in range(w):
        for y in range(h):
            if c.im.getpixel((x, y))[3] < 255 and (x, y) not in outside:
                c.im.putpixel((x, y), color(tone))
    c.px = c.im.load()


# ---------- Крыши ----------

# Мох остаётся зелёным, меняется только цвет самой черепицы: оттенок, насыщенность, яркость
# Красная черепица художника на всю крышу слишком яркая, поэтому «brick» — она же, но приглушённая
ROOF_COLORS = {"brick": (10, 0.8, 0.82), "brown": (20, 0.6, 0.76), "graphite": (215, 0.18, 0.7), "green": (105, 0.36, 0.62), "blue": (208, 0.42, 0.72)}


def paint_roof(im, change):
    out = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a == 0 or 60 < h * 360 < 180:
                continue
            c = colorsys.hsv_to_rgb(change[0] / 360, s * change[1], v * change[2])
            out.putpixel((x, y), tuple(round(k * 255) for k in c) + (a,))
    return out


def soften(im, tiles, amount=0.4):
    """Большой скат не должен спорить с тем, что происходит на улице: черепица ближе к своему среднему цвету."""
    pixels = [p for p in (tiles[13].getpixel((x, y)) for x in range(CELL) for y in range(CELL)) if p[3] == 255]
    mean = [sum(p[i] for p in pixels) / len(pixels) for i in range(3)]
    out = im.copy()
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = im.getpixel((x, y))
            h, s, _ = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a == 0 or 60 < h * 360 < 100 and s > 0.4:
                continue
            out.putpixel((x, y), tuple(round(v + (m - v) * amount) for v, m in zip((r, g, b), mean)) + (a,))
    return out


# У черепицы 8 на 16 пикселей: по столько штук на клетку
SHINGLE_W, SHINGLE_H = 8, 16
WORN_ROOFS = 6


def wear_roof(tile, level, rnd):
    """Часть черепиц выгорела, часть потемнела. level — от 1 до WORN_ROOFS."""
    out = tile.copy()
    for sy in range(0, CELL, SHINGLE_H):
        for sx in range(0, CELL, SHINGLE_W):
            if rnd.random() > 0.12 + level * 0.1:
                continue
            tone = rnd.choice((0.86, 0.91, 0.95, 1.05))
            for y in range(sy, sy + SHINGLE_H):
                for x in range(sx, sx + SHINGLE_W):
                    r, g, b, a = out.getpixel((x, y))
                    k = tone
                    out.putpixel((x, y), (min(255, round(r * k)), min(255, round(g * k)), min(255, round(b * k)), a))
    return out


def roofs():
    for name, change in ROOF_COLORS.items():
        tiles = [paint_roof(Image.open(f"{RED_ROOF}/red_roof_{i}.png").convert("RGBA"), change) for i in range(1, 21)]
        os.makedirs(f"{ROOFS}/{name}", exist_ok=True)
        # После двадцати кусков художника — поношенный ближний скат и дальний
        rnd = random.Random(name)
        worn = [wear_roof(tiles[source - 1], level, rnd) for source in (14, 6) for level in range(1, WORN_ROOFS + 1)]
        for i, tile in enumerate(tiles + worn, 1):
            soften(tile, tiles).save(f"{ROOFS}/{name}/{name}_roof_{i}.png")
        canopy(f"canopy_{name}", tiles)


def canopy(name, tiles):
    """Козырёк на двух столбах. Вынос 70 см: столбы стоят на столько же ближе к нам, чем стена."""
    rnd = random.Random(name)
    reach = top_px(70)
    w = 5 * CELL
    # Стена касается земли на строке ground, столбы — на reach ниже
    ground = 176
    c = Canvas(w, ground + reach + 4)
    for x, side in ((17, 1), (w - 26, -1)):
        c.rect(x - 2, ground + reach - 2, x + 11, ground + reach + 2, SHADOW)
        # Брус пилёный: кромки прямые, один скол и трещина. Под свесом он в тени
        end = ground + reach - 1
        # Каменная подставка: светлый верх, ровный перед, столб стоит внутри верха
        c.framed(x - 2, end - 11, x + 10, end, "6d6964", "3a3734")
        c.rect(x - 1, end - 10, x + 9, end - 4, "8d8983")
        c.framed(x, 46, x + 8, end - 6, OAK, OAK_LINE)
        c.rect(x, end - 5, x + 9, end - 5, "54504c")
        c.rect(x + 1, 46, x + 1, end - 7, "7d5836")
        c.rect(x + 7, 46, x + 7, end - 7, OAK_MID)
        crack, cut = rnd.randint(84, 120), rnd.randint(130, 170)
        c.rect(x + 4, crack, x + 4, crack + 21, OAK_MID)
        c.rect(x + 5, crack + 18, x + 5, crack + 30, OAK_MID)
        c.rect(x + 8, cut, x + 8, cut + 2, (0, 0, 0, 0))
        c.rect(x + 7, cut, x + 7, cut + 2, OAK_LINE)
        for i, k in enumerate((OAK_LOW,) * 9 + (OAK_MID,) * 5):
            c.rect(x + 1, 55 + i, x + 7, 55 + i, k)
        # Подкос под балкой, целиком в тени
        for i in range(13):
            sx = x + 9 + i if side > 0 else x - 1 - i
            c.rect(sx, 64 - i, sx, 68 - i, OAK_LOW)
            c.dot(sx, 64 - i, OAK_MID)
            c.dot(sx, 69 - i, OAK_LINE)
            c.dot(sx, 63 - i, OAK_LINE)
    # Балка: верх в тени черепицы, ребро, перед, тёмный низ
    c.framed(12, 42, w - 13, 56, OAK, OAK_LINE)
    c.rect(13, 43, w - 14, 49, OAK_LOW)
    c.rect(13, 50, w - 14, 50, "7d5836")
    c.rect(13, 54, w - 14, 55, OAK_MID)
    for a, b in ((30, 52), (92, 53)):
        c.rect(a, b, a + 17, b, OAK_MID)
    # Под коньком и у свеса черепица художника со мхом
    for i, (upper, lower) in enumerate(((13, 17), (15, 18), (14, 19), (14, 18), (16, 20))):
        c.im.alpha_composite(tiles[upper - 1], (i * CELL, 0))
        c.im.alpha_composite(tiles[lower - 1], (i * CELL, CELL))
    # Примыкание к стене: жестяной фартук с потёками
    for x in range(12, w - 12):
        c.rect(x, 0, x, 1 + (x // 9 % 3 == 0), METAL_LOW)
        c.dot(x, 0, METAL_LINE)
    c.has_top = True
    c.save(name)


# ---------- Фасады ----------

# Через сколько клеток повторяется рисунок фасада и забора
WIDE = 8


def facade(name, base, draw_wall, dirt):
    """Как обои: 180 строк между верхом стены и землёй, рисунок повторяется через WIDE клеток.
    Внизу цоколь из камней разного тона, над ним стена грязнее."""
    rnd = random.Random(name)
    w = CELL * WIDE
    c = Canvas(w, 180)
    c.rect(0, 0, w - 1, 179, base)
    draw_wall(c, rnd, w, 158)
    level = [0] * w
    height = 9
    for x in range(w):
        # К краям куска высота возвращается, чтобы повтор не был виден
        height += rnd.choice((-1, 0, 0, 1)) if x < w - 12 else (9 > height) - (9 < height)
        height = min(16, max(4, height))
        level[x] = height
    for x in range(w):
        for y in range(158 - level[x], 158):
            c.dot(x, y, shade("%02x%02x%02x" % c.im.getpixel((x, y))[:3], dirt if y < 158 - level[x] // 2 else dirt - 0.06))
    for row in range(2):
        y, x = 158 + row * 11, -rnd.randint(4, 20)
        widths = []
        while sum(widths) < w - 20:
            widths.append(rnd.randint(18, 34))
        widths[-1] += w - sum(widths)
        for width in widths:
            tone = rnd.choice(("6e6762", "726b66", "68625d", "766f6a"))
            for i in range(width):
                for j in range(11):
                    k = "4f4a47" if j == 10 or i == width - 1 else shade(tone, 1.1) if j == 0 else tone
                    c.dot((x + i) % w, y + j, k)
            if rnd.random() < 0.4:
                for j in range(4):
                    c.dot((x + width // 2 + j // 2) % w, y + 2 + j, "5b5551")
            x += width
    os.makedirs(WALLPAPERS, exist_ok=True)
    for i in range(WIDE):
        part = c.im.crop((i * CELL, 0, (i + 1) * CELL, 180)).convert("RGB")
        part.save(f"{WALLPAPERS}/{name}_{i}.png")
        part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel_{i}.png")


def upper_facade(name, base, draw_wall):
    """Стена второго этажа: отделка до самого низа, ни цоколя, ни грязи от земли. Рисунок свой, чтобы не повторял нижний."""
    w = CELL * WIDE
    c = Canvas(w, 180)
    c.rect(0, 0, w - 1, 179, base)
    draw_wall(c, random.Random(name + "_upper"), w, 180)
    for i in range(WIDE):
        c.im.crop((i * CELL, 0, (i + 1) * CELL, 180)).convert("RGB").save(f"{WALLPAPERS}/{name}_upper_{i}.png")


def plaster(light, dark):
    """Штукатурка спокойная: короткие следы тёрки кучками, без пятен и трещин — они выдают повтор."""
    def draw_wall(c, rnd, w, bottom):
        for _ in range(16):
            cx, cy, tone = rnd.randrange(w), rnd.randrange(8, bottom - 10), rnd.choice((light, dark))
            for _ in range(rnd.randint(4, 9)):
                x, y = cx + rnd.randint(-14, 14), cy + rnd.randint(-6, 6)
                for i in range(rnd.randint(2, 6)):
                    c.dot((x + i) % w, y, tone)

    return draw_wall


def siding(light, low, line):
    """Обшивка: доски по 10 px со стыками вразбежку, одна потемнела, одна отошла."""
    def draw_wall(c, rnd, w, bottom):
        base = c.im.getpixel((0, 0))[:3]
        joint = 0
        for row, y in enumerate(range(0, bottom, 10)):
            tone = rnd.choice((1, 1, 0.97, 1.02, 0.93))
            c.rect(0, y, w - 1, y + 8, shade("%02x%02x%02x" % base, tone))
            c.rect(0, y, w - 1, y, light)
            c.rect(0, y + 8, w - 1, y + 8, low)
            c.rect(0, y + 9, w - 1, y + 9, line)
            joint = (joint + rnd.randint(34, 90)) % w
            c.rect(joint, y + 1, joint, y + 8, line)
            for nail in (joint - 3, joint + 3):
                c.dot(nail % w, y + 4, low)
            if rnd.random() < 0.3:
                x = rnd.randrange(w)
                for i in range(rnd.randint(8, 20)):
                    c.dot((x + i) % w, y + 9, low)
                    c.dot((x + i) % w, y + 10, line)

    return draw_wall


def vertical_boards(tones, line):
    def draw_wall(c, rnd, w, bottom):
        x = 0
        for width in (13, 16, 15, 17, 14, 18, 12, 23, 16, 14, 19, 13, 15, 17, 12, 22):
            tone = rnd.choice(tones)
            joint = rnd.randrange(30, 130)
            for part, (y0, y1) in enumerate(((0, joint), (joint + 1, bottom - 1))):
                k = shade(tone, 1 if part == 0 else rnd.choice((0.95, 1.04)))
                c.rect(x, y0, x + width - 1, y1, k)
                c.rect(x, y0, x, y1, shade(k, 1.09))
                for nail in (x + 3, x + width - 4):
                    c.dot(nail, joint - 3 if part == 0 else joint + 4, line)
                if rnd.random() < 0.6:
                    gy = rnd.randrange(y0 + 4, max(y0 + 5, y1 - 26))
                    gx = x + rnd.randrange(4, width - 4)
                    c.rect(gx, gy, gx, gy + rnd.randint(10, 22), shade(k, 0.88))
            c.rect(x, joint, x + width - 1, joint, line)
            c.rect(x + width - 1, 0, x + width - 1, bottom - 1, line)
            if rnd.random() < 0.4:
                ky = rnd.randrange(20, 140)
                c.rect(x + 5, ky - 1, x + 7, ky + 2, shade(tone, 0.84), 1)
                c.rect(x + 5, ky, x + 7, ky + 1, shade(tone, 0.7))
            x += width

    return draw_wall


def facades():
    for name, base, draw_wall, dirt in (
            ("facade_cream", "a39379", plaster("aa9a7f", "9b8b72"), 0.93),
            ("facade_white", "aeaaa3", siding("bbb7b0", "a19d96", "87837d"), 0.93),
            ("facade_ochre", "988058", plaster("9f875f", "907953"), 0.93),
            ("facade_wood", "735546", vertical_boards(("775a48", "735546", "7a5c49", "6f5344"), "4c392d"), 0.92),
            ("facade_grey", "828079", plaster("8a8881", "7a7872"), 0.93)):
        facade(name, base, draw_wall, dirt)
        upper_facade(name, base, draw_wall)


# ---------- Крыльцо ----------

def porch():
    """Дощатая площадка глубиной 100 см и ступенька 28 см, каждая высотой 15 см. Стыки досок только на лагах, там же гвозди."""
    ground, step = 92, 18
    c = Canvas(4 * CELL, 96)
    s = Scene(4 * CELL, 96, ground)
    rnd = random.Random(8)
    s.add(box(18, 110, 0, 10, 1.5, step), WOOD_TONES, -1.2)
    for i in range(2):
        s.board(16, 112, 8, 10, i * 9 - 1, i * 9 + 8.1, WOOD_TONES, rnd, marks=2, tone=0.9, wear=0)
        for x in (21, 64, 106):
            nail(c, ground, x, 10, i * 9 + 4.5)
    s.board(18, 110, 0.5, 8, 0, 1.6, WOOD_TONES, rnd, tone=-0.3, wear=0)
    deck(c, s, ground, step, rnd)
    s.board(1, 127, 10, 18, step, step + 1.6, WOOD_TONES, rnd, marks=2, tone=-0.3)
    finish(c, s, "porch", back=90)

    # То же крыльцо со двора: ступенька за площадкой ниже неё, её перед не виден
    rnd = random.Random(12)
    c, s = Canvas(4 * CELL, 72), Scene(4 * CELL, 72, 92)
    for i in range(2):
        s.board(17, 111, 8, 10, 64 + i * 9, 64 + i * 9 + 8.6, WOOD_TONES, rnd)
    deck(c, s, 92, 0, rnd)
    finish(c, s, "porch_back", back=90, skirt=0)


def deck(c, s, ground, near, rnd):
    lags = 5, 33, 64, 95, 122
    top = 20
    s.add(box(2, 126, 0, top - 2.2, near + 1.5, near + 63), WOOD_TONES, -2)
    s.add(box(88, 118, top - 2.2, top - 1.9, near + 28, near + 50), ("1a120b",) * 6, seam=False)
    y = near - 0.5
    for i, h in enumerate((11, 10, 12, 10, 11, 10)):
        joint = (0, 64, 33, 0, 95, 33)[i]
        for a, b in ((0.5, joint), (joint, 127.5)) if joint else ((0.5, 127.5),):
            f = box(a, b, top - 2, top, y, y + h - 0.4)
            if i == 3:
                # Проломленная доска: щепки вдоль волокна, под ними видна темнота
                hole = union(*(box(100 - r, 104 + q, 0, 40, y + 1.2 + k * 1.7, y + 1.2 + k * 1.7 + 1.71) for k, (r, q) in enumerate(((3, 4), (7, 6), (4, 9), (8, 5), (2, 7)))))
                f = minus(f, hole)
            s.add(f, WOOD_TONES, rnd.choice((-0.55, 0, 0, 0.5)), solids_grain(rnd, a, b, y, h))
        first, last = near + (36 if near else 28), near + (58 if near else 50)
        for x in lags:
            if 40 < x < 90 and first - 2 < y + h / 2 < last + 2 or i == 3 and x == 95:
                continue
            for side in ((-2, 2) if x == joint else (0,)):
                nail(c, ground, x + side, top, y + h / 2)
        y += h
    # Половик у двери: плетёный, тонкий, с бахромой по бокам
    strands = "7a4f45", "8a5f4a", "7a4f45", "5f4a3c"

    def weave(x, h, d, n):
        tones = [strands[int(v // 3) % 4] if (int(a) + int(v)) % 4 else shade(strands[int(v // 3) % 4], 0.88) for a, v in zip(x, d * solids.DEPTH)]
        return np.zeros(x.shape), tones

    s.add(box(42, 87, top, top + 0.9, first, last), ("4a352c",) * 6, mark=weave)
    for r in range(row(ground, top + 1, last) + 2, row(ground, top + 1, first), 2):
        lean = r // 2 % 3 - 1
        c.rect(38 + (lean == 0), r, 41, r, "a08a5c")
        c.rect(88, r, 90 + (lean > 0), r, "a08a5c")


def solids_grain(rnd, a, b, y, h):
    """Один-два штриха вдоль доски и редкий сучок."""
    lines = [(rnd.uniform(a + 4, max(a + 5, b - 22)), rnd.uniform(8, 20), rnd.uniform(0.25, 0.75)) for _ in range(1 + (b - a > 70))]

    def mark(x, height, d, n):
        out = np.zeros(x.shape)
        for start, size, across in lines:
            out[(n[1] > 0.7) & (np.floor(d * solids.DEPTH) == math.floor((y + h * across) * solids.DEPTH)) & (x > start) & (x < min(b - 2, start + size))] = -1
        return out
    return mark


def lantern():
    """Уличный фонарь у двери: пластина на стене, кронштейн выгнут к нам, на нём колпак и стакан с рёбрами, внутри лампа."""
    metal_hi, metal, metal_low, line = "6d7377", "454a52", "33373e", "212227"
    for is_glow in (False, True):
        c = Canvas(16, 30)
        c.rect(6, 2, 10, 8, SHADOW)
        for y in range(9, 28):
            c.rect(6, y, 14 - (y > 24) - max(0, 12 - y), y, SHADOW)
        c.framed(4, 0, 9, 6, metal, line)
        c.dot(5, 1, metal_hi)
        c.dot(8, 1, metal_hi)
        # Кронштейн идёт от стены к нам, поэтому виден сверху полоской
        c.rect(5, 6, 8, 9, line)
        c.rect(6, 2, 7, 9, metal_hi)
        c.rect(6, 1, 7, 1, line)
        # Колпак — конус: широкий нижний край, свет по верхнему скату
        for y in range(8, 14):
            half = (2, 3, 4, 5, 6, 6)[y - 8]
            c.rect(7 - half, y, 6 + half, y, line)
            if half > 2:
                c.rect(8 - half, y, 5 + half, y, metal)
                c.rect(8 - half, y, 5, y, metal_hi)
        c.rect(1, 13, 12, 13, line)
        for y in range(14, 24):
            inset = 3 + (y > 19)
            c.rect(inset, y, 13 - inset, y, "7f8a82" if y < 16 else "a9b0a0")
            for x in (inset, 13 - inset):
                c.dot(x, y, line)
        c.rect(6, 14, 7, 15, metal_low)
        c.rect(6, 16, 7, 19, "e4dcb8")
        c.dot(6, 20, "c9bf98")
        c.dot(7, 20, "c9bf98")
        c.rect(4, 24, 9, 25, line)
        c.rect(5, 24, 8, 24, metal)
        c.rect(6, 26, 7, 26, line)
        c.has_top = True
        if is_glow:
            glow = Canvas(16, 30)
            for y in range(14, 24):
                inset = 4 + (y > 19)
                for x in range(inset, 14 - inset):
                    d = abs(x - 6.5) + abs(y - 18) / 2
                    glow.dot(x, y, "fff8e0" if d < 2 else "fff0c0" if d < 3.5 else "f0d49a")
            glow.save("porch_lamp_glow", flat="свечение")
        else:
            c.save("porch_lamp")


FONT = {"0": ("111", "101", "101", "101", "111"), "1": ("010", "110", "010", "010", "111"), "2": ("111", "001", "111", "100", "111"),
        "3": ("111", "001", "111", "001", "111"), "4": ("101", "101", "111", "001", "001"), "5": ("111", "100", "111", "001", "111"),
        "6": ("111", "100", "111", "101", "111"), "7": ("111", "001", "010", "010", "010"), "8": ("111", "101", "111", "101", "111"),
        "9": ("111", "101", "111", "001", "111")}


def numbers():
    for number in range(1, 20, 2):
        text = str(number)
        c = Canvas(24, 18)
        c.framed(0, 0, 23, 16, "3f5670", "23303f")
        c.rect(1, 1, 22, 1, "6b829b")
        x = 12 - len(text) * 4 + 1
        for digit in text:
            for row, line in enumerate(FONT[digit]):
                for i, bit in enumerate(line):
                    if bit == "1":
                        c.rect(x + i * 2, 4 + row * 2, x + i * 2 + 1, 5 + row * 2, "cbc1ba")
            x += 8
        c.save(f"house_number_{number}", flat="жестяная табличка на стене, толщиной меньше сантиметра")


# ---------- Заборы ----------

# Светлый и основной тон краски, волокна, контур. Облезлая краска открывает серое дерево
FENCES = {"white": Paint("b8b0a6", "a69e95", "8d857d", "5a534e"), "wood": Paint(OAK_HI, "7a5633", OAK_MID, OAK_LINE), "green": Paint("6b7a58", "596a4a", "49573d", "2b3423")}
# Доски в заборе одной формы: их пилили разом
CUTS = {"white": "point", "wood": "round", "green": "slant"}
BARE = {"white": "85766a", "wood": "8a735a", "green": "7a6248"}


# Концевые клетки целых секций идут после всех шести
SECTION, ENDS = 4, 6


def fences():
    """Штакетник высотой 90 см секциями по SECTION клетки: четыре целых, в одной нет доски, в одной доска сломана.
    Секции стыкуются в любом порядке: одна дыра на весь рисунок повторялась бы вдоль всего забора.
    Вглубь участка вместо забора растут кусты: с торца штакетник похож на верёвку."""
    height, w, missing, broken = 52, CELL * SECTION, 4, 5
    for name, paint in FENCES.items():
        for section in range(6):
            fence_section(name, paint, section, random.Random(f"{name}{section}"), height, w, section == missing, section == broken)
        for section in range(missing):
            for last in range(SECTION):
                fence_section(name, paint, section, random.Random(f"{name}{section}"), height, w, False, False, last)

        # Столб: прямой брус, на нём дощечка-крышка со свесом, под ней тень
        tones = paint.line, shade(paint.grain, 0.8), paint.grain, paint.base, paint.light, shade(paint.light, 1.08)
        ground = height + 9
        c = Canvas(16, height + 12)
        s = Scene(16, height + 12, ground)

        def damp(x, h, d, n):
            crack = (np.floor(x) == 7) & (h > 24) & (h < 33) | (np.floor(x) == 6) & (h > 17) & (h <= 24)
            front = n[1] < 0.5
            return -1.0 * (h < 6 + (np.floor(x) * 5 % 4)) - 1.0 * crack - 1.6 * (h > 44.5) + front * (1.0 * (x < 4) - 0.9 * (x > 10))

        s.add(box(2, 12, 0, 47, 0, 7), tones, 0, damp)
        s.add(box(1, 13, 47, 49.6, -1, 8), tones, 0.4)
        for x, tall in ((0, 3), (1, 5), (3, 2), (9, 3), (11, 6), (13, 4), (14, 2)):
            c.rect(x, ground - tall + 1, x, ground + 1, ("5b6f34", "4d6129", "68832e")[x % 3])
        finish(c, s, f"fence_{name}_post", back=14, skirt=5)


def fence_section(name, paint, section, rnd, height, w, is_missing, is_broken, last=None):
    """last — клетка, где забор кончается: доски, которую разрезал бы столб, в ней нет, рисуется только эта клетка."""
    c = Canvas(w, height + 3)
    c.rect(0, height - 1, w - 1, height + 2, SHADOW)
    for y in (15, 35):
        c.rect(0, y, w - 1, y + 5, paint.line)
        c.rect(0, y + 1, w - 1, y + 4, paint.grain)
        c.rect(0, y + 1, w - 1, y + 1, paint.base)
    # Доски с зазором в 3 px занимают ровно секцию
    x, damaged, widths = 1, rnd.randrange(3, 6), [12, 10, 11, 12, 11, 10, 12, 12, 11]
    rnd.shuffle(widths)
    odd = rnd.randrange(len(widths))
    for i, width in enumerate(widths):
        # У столба такой же просвет, как между досками: последняя доска шире или рядом встаёт узкая
        edge = SECTION * CELL if last is None else (last + 1) * CELL - 11
        if last is not None and x + width + 1 > edge:
            if edge - x >= 9 and x < edge:
                picket(c, x, 1, edge - x - 2, height, rnd, paint, BARE[name], CUTS[name], False)
            x += width + 3
            continue
        room = edge - x - width
        if last is not None and x >= last * CELL and 6 < room < 12:
            x, width = x + (room - 4) // 3, width + (room - 4) // 2
        if is_missing and i == damaged:
            c.rect(x + 2, 17, x + 3, 18, NAIL)
            c.rect(x + 7, 37, x + 8, 38, NAIL)
        else:
            is_stump = is_broken and i == damaged
            low = 14 if is_stump else 2 if i == odd else rnd.randint(0, 1)
            picket(c, x, low, width, height, rnd, paint, BARE[name], CUTS[name], is_stump)
            # Доска стоит перед прожилинами и бросает на них тень. От обломка на верхнюю тени нет, на ней остался гвоздь
            for rail in (35,) if is_stump else (15, 35):
                c.rect(x + width, rail + 1, min(x + width, w - 1), rail + 4, shade(paint.grain, 0.72))
            if is_stump:
                c.rect(x + 7, 17, x + 8, 18, NAIL)
        x += width + 3
    # Пучки травы у досок: в середине выше, края сходят на нет
    x = rnd.randint(0, 8)
    while x < w - 4:
        size, tall = min(rnd.randint(4, 9), w - x), rnd.randint(4, 8)
        for i in range(size):
            blade = max(1, round(tall * math.sin(math.pi * (i + 0.5) / size)) - (i * 7 + x) % 3)
            c.rect(x + i, height - blade, x + i, height, ("5b6f34", "4d6129", "68832e")[(i * 2 + x) % 3])
        x += size + rnd.randint(2, 12)
    c.has_top = True
    for i in range(SECTION) if last is None else (last,):
        part = Canvas(CELL, height + 3)
        part.im.paste(c.im.crop((i * CELL, 0, (i + 1) * CELL, height + 3)), (0, 0))
        part.has_top = True
        part.save(f"fence_{name}_{(section if last is None else section + ENDS) * SECTION + i}")


def picket(c, x, y, w, end, rnd, paint, bare, cut, is_broken):
    tone = rnd.choice((1, 0.95, 1.04))
    light, base, grain, line = (shade(k, tone) for k in (paint.light, paint.base, paint.grain, paint.line))
    damp, level = shade(base, 0.74), rnd.randint(4, 7)
    for i in range(w):
        d = min(i, w - 1 - i)
        drop = {"round": max(0, 3 - d), "point": max(0, w // 2 - d) * 2 // 3, "slant": i // 3}[cut]
        # Сломанная: косой скол и одна длинная щепка
        drop = (i * 3 // 4 + (0 if i in (3, 4) else 3) if is_broken else drop)
        for row in range(y + drop, end):
            is_edge = i in (0, w - 1) or row == y + drop
            k = line if is_edge else light if i == 1 or row < y + drop + 3 else grain if i == w - 2 else base
            # У земли доска сырая: темнее, граница у каждой своя и плавная
            if not is_edge and row > end - level - round(1.5 * math.sin(i / 2.2 + x)):
                k = damp
            if is_broken and not is_edge and row < y + drop + 2:
                k = shade(bare, 1.15)
            c.dot(x + i, row, k)
    for ny in (17, 37):
        if ny > y + 6:
            c.dot(x + w // 2, ny, NAIL)
            c.dot(x + w // 2, ny + 1, line)
    if rnd.random() < 0.6:
        gx, gy = x + rnd.randint(3, w - 4), rnd.randint(20, 28)
        c.rect(gx, gy, gx, gy + rnd.randint(5, 14), grain)


# ---------- Двор ----------

def mailbox():
    """Почтовый ящик-тоннель глубиной 30 см на столбике: спереди откидная дверца, сбоку рычаг с флажком."""
    tones = "26343f", "354651", "465a68", "587080", "6a8292", "8199a7"
    ground = 66
    c, s = Canvas(CELL, 72), Scene(CELL, 72, ground)
    s.add(box(12, 19, 0, 28, 6, 12), WOOD_TONES, 0, lambda x, h, d, n: -1.0 * ((np.floor(x) == 14) & (h > 8) & (h < 19)))

    body = union(box(5, 26, 28, 37, 0, 19), both(rod_d(15.5, 37, 10.5, 0, 19), box(0, 40, 36.9, 60, -1, 20)))
    s.add(body, tones, 0)
    # Крышка спереди: ободок чуть шире корпуса
    s.add(minus(union(box(4.4, 26.6, 27.6, 37, -1, 0.6), both(rod_d(15.5, 37, 11.1, -1, 0.6), box(0, 40, 36.9, 60, -2, 20))),
                union(box(6.5, 24.5, 29.5, 37, -3, 3), both(rod_d(15.5, 37, 9, -3, 3), box(0, 40, 36.9, 60, -4, 20)))), tones, 0.5)
    # Откидная дверца: ручка вверху, петли внизу
    y = row(ground, 43, 0)
    c.rect(13, y, 17, y + 1, "26343f")
    c.rect(13, y, 17, y, "a3b5c0")
    c.rect(14, y + 3, 17, y + 3, "465a68")
    y = row(ground, 30, 0)
    for x in (8, 20):
        c.rect(x, y, x + 2, y, "26343f")
        c.rect(x, y - 1, x + 2, y - 1, "8199a7")
    c.rect(5, row(ground, 28.2, 0), 25, row(ground, 28.2, 0), "26343f")
    for x, r, w in ((8, 8, 2), (20, 12, 1), (12, 14, 1), (22, 19, 1)):
        c.rect(x, r, x + w, r + (w > 1), "6b5a55")
    # Рычаг на боку поднят, полотнище вбок
    c.rect(27, 11, 27, 25, "26343f")
    c.dot(26, 25, "8199a7")
    c.framed(27, 10, 31, 14, "9c4a3d", "5b2a24")
    c.rect(28, 11, 30, 11, "b5604f")
    for x, tall in ((10, 2), (11, 5), (12, 3), (18, 4), (20, 6), (21, 3), (22, 2)):
        foot = row(ground, 0, 6) + 1
        c.rect(x, foot - tall, x, foot, ("5b6f34", "4d6129", "68832e")[x % 3])
    finish(c, s, "mailbox", ground_shadow((CELL, 72), (19, ground - 5, 8, 2.5), (24, ground - 3, 7.5, 4)), back=30, skirt=0)


def bench():
    """Скамейка: чугунные боковины, у них передняя нога и задняя стойка спинки, доски прикручены к стойкам болтами."""
    ground = 70
    rnd = random.Random(21)
    c, s = Canvas(3 * CELL, 74), Scene(3 * CELL, 74, ground)
    for x in (10, 81):
        s.add(box(x, x + 5, 0, 21, 1, 5), IRON_TONES, -0.3)
        s.add(box(x - 1, x + 6, 0, 2, -1, 7), IRON_TONES, 0.6, seam=False)
        s.add(box(x, x + 5, 0, 45, 26.5, 29), IRON_TONES, -0.6)
        s.add(box(x + 1, x + 4, 18, 21, 4, 26), IRON_TONES, -1)
    for i in range(3):
        s.board(2.5, 93, 21, 23.6, i * 9 - 1, i * 9 + 7.4, WOOD_TONES, rnd, marks=2, tone=(0.2, -0.3, 0.1)[i])
    s.board(3, 93, 30, 37, 23, 25, WOOD_TONES, rnd, marks=2, tone=0.4)
    s.board(3, 92, 39.5, 46.5, 23, 25, WOOD_TONES, rnd, marks=2, tone=0.1)
    for x in (12, 83):
        for i in range(3):
            nail(c, ground, x, 23.6, i * 9 + 3)
        for h in (34, 43):
            nail(c, ground, x, h, 23)
    under = Canvas(3 * CELL, 74)
    # Под сиденьем темно, края тени неровные
    for r in range(row(ground, 21, 0), ground + 1):
        inset = max(0, 3 - (ground - r)) * 2 + (r * 5 % 7 == 0)
        under.rect(7 + inset, r, 92 - inset, r, SHADOW)
    finish(c, s, "bench", under.im, back=40, skirt=0)


def barrel():
    """Дубовая бочка для дождевой воды: клёпки, у краёв уже и темнее, железные обручи, бока выпуклые."""
    rnd = random.Random(6)
    c = Canvas(2 * CELL, 74)
    cx, low, high = 31, 61, 14
    solid(c, lambda x, y: is_in_ellipse(x, y, 35, 63, 22, 10), SHADOW, lambda x, y: SHADOW)
    tones = [rnd.choice((0.93, 1, 1.05)) for _ in range(12)]

    def half(y):
        return 17 + 3.4 * math.sin(math.pi * min(1, max(0, (y - high) / (low - high))))

    for x in range(64):
        for y in range(high, 74):
            # Строка бочки, которой принадлежит точка: горизонтали прогнуты вниз
            u = (x + 0.5 - cx) / half(min(y, low))
            if abs(u) > 1:
                continue
            row = y - 8.5 * math.sqrt(1 - u * u)
            if not high <= row <= low:
                continue
            angle = math.asin(u) / math.pi + 0.5
            stave = angle * 9
            k = shade(OAK_HI, tones[int(stave)] * (0.62 if u < -0.85 else 0.85 if u < -0.6 else 1 if u < 0 else 0.86 if u < 0.4 else 0.7 if u < 0.75 else 0.54))
            if abs(u) > 0.955 or row > low - 1.2:
                k = OAK_LINE
            for hoop in (high + 7, high + 23, high + 39):
                if hoop <= row < hoop + 4:
                    k = "262321" if row >= hoop + 3 or abs(u) > 0.93 else "6d7275" if -0.65 < u < -0.2 else "4a4e52" if u < 0.4 else "383b3f"
            c.dot(x, y, k)
    # Швы клёпок сквозные: одна доска сверху донизу, к бокам чаще и гнётся по пузу
    for k in range(1, 9):
        u = math.sin((k / 9 - 0.5) * math.pi)
        for r in range(high + 1, low):
            x, y = int(cx + u * half(r)), round(r + 8.5 * math.sqrt(1 - u * u))
            if not any(hoop <= r < hoop + 4 for hoop in (high + 7, high + 23, high + 39)):
                c.dot(x, y, OAK_LOW)
    # Обод: светлый торец клёпок кругом, внутри мокрая стенка, вода ниже
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, high, 17.5, 8.5), OAK_LINE, lambda x, y: "a0774a")
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, high, 14.5, 5.8), OAK_LINE, lambda x, y: OAK_LOW if (x - 1) % 5 else OAK_LINE)
    for y in range(high - 6, high + 7):
        for x in range(cx - 14, cx + 14):
            if is_in_ellipse(x, y, cx, high, 13.6, 4.9) and is_in_ellipse(x, y, cx, high + 3.4, 13.8, 5.4):
                c.dot(x, y, "2f4048" if not is_in_ellipse(x, y, cx, high + 4.4, 13.8, 5.4) else "3f5660")
    c.path([(24, 16), (29, 17), (34, 17)], "6f8a92")
    c.path([(36, 14), (39, 15)], "5b7680")
    # Берёзовый лист
    for x, y, k in ((26, 14, "8a7a35"), (27, 14, "a5934a"), (28, 13, "a5934a"), (27, 15, "6e6029"), (28, 14, "8a7a35"), (29, 13, "8a7a35"), (30, 12, "6e6029")):
        c.dot(x, y, k)
    fill_holes(c, OAK_LINE)
    c.has_top = True
    c.save("barrel")


def dog_house():
    """Конура глубиной 60 см: двускатная крыша коньком вдоль, в стене лаз, за ним пол с соломой. Рядом миска с водой."""
    ground = 88
    rnd = random.Random(31)
    c, s = Canvas(3 * CELL, 92), Scene(3 * CELL, 92, ground)
    hole = union(box(28, 52, 2, 14, -5, 8), both(rod_d(40, 14, 12, -5, 8), box(0, 96, 13.9, 90, -9, 9)))
    x = 9
    for w in (10, 11, 10, 11, 10, 10):
        s.add(minus(box(x, x + w, 0, 32, 0, 2.6), hole), WOOD_TONES, rnd.choice((-0.35, 0, 0.3)),
              (lambda left: lambda a, h, d, n: -1.0 * ((np.floor(a) == left + 4) & (h > 5) & (h < 17)))(x))
        x += w
    # Внутри: пол светлее, стены уходят в темноту
    s.add(box(12, 68, 0, 2, 0.3, 33), (OAK_LINE, "1c130d", "2b1d13", "44301d", "563e24", "6b4b2d"), 0.8, lambda a, h, d, n: -0.3 * (d - 2))
    s.add(minus(box(9, 71, 0, 32, 2.6, 35), box(12, 68, 0, 31, 2, 32)), ("1c130d",) * 6, seam=False)
    slope, ridge, eave = 0.5, 21, 28
    # Дальний скат с этой камеры скрыт за коньком
    surface = lambda px, d: eave + 2.4 + (d + 4) * slope
    for i in range(4):
        a, b = -4 + i * 6.25, -4 + i * 6.25 + 6
        f = both(both(below(surface), lambda px, h, d: surface(px, d) - 2.4 - h), box(4 + rnd.choice((0, 1)), 76 - rnd.choice((0, 1)), 0, 90, a, b))
        s.add(f, RED_TONES, rnd.choice((-0.4, 0, 0.35)), flaked(rnd, a, b))
        for nx in (13, 66):
            c.dot(nx, row(ground, surface(0, (a + b) / 2), (a + b) / 2), "4a2520")
    s.add(box(3, 77, eave + 14, eave + 17, ridge - 2.5, ridge + 2.5), RED_TONES, 0.4)
    # Миска
    s.add(minus(post(87, 5, 6.5, 0, 2.8), post(87, 5, 5, 0.6, 9)), IRON_TONES, 0.6)
    s.add(post(87, 5, 5.2, 0, 1.6), ("2f4048", "2f4048", "2f4048", "3f5660", "3f5660", "4d6974"), -0.4, seam=False)
    # Солома на полу у порога, несколько стеблей свисают
    for i in range(26):
        px, py = rnd.randint(29, 47), rnd.randint(row(ground, 2, 9), row(ground, 2, 1))
        lean = rnd.choice((-1, 0, 0, 1))
        c.path([(px, py), (px + rnd.randint(3, 6), py + lean)], rnd.choice(("a08a4e", "8a7440", "b59d5e", "75612f")))
    for px, py, size in ((24, 89, 5), (36, 90, 4), (55, 89, 3)):
        c.path([(px, py), (px + size, py + (px % 2))], "a08a4e")
    finish(c, s, "dog_house", back=60, skirt=16)


def flaked(rnd, a, b):
    """Краска слезла пятнами: видно дерево."""
    spots = [(rnd.uniform(8, 70), rnd.uniform(a + 1, b - 1), rnd.uniform(3, 7)) for _ in range(rnd.choice((0, 1, 2)))]

    def mark(x, h, d, n):
        colors = [None] * len(x)
        for px, pd, size in spots:
            for i, (u, v) in enumerate(zip(x, d)):
                if n[1][i] > 0.5 and abs(u - px) / size + abs(v - pd) / 1.7 < 1:
                    colors[i] = "7d5f4a" if v < pd + 0.8 else "6b4b3a"
        return np.zeros(x.shape), colors
    return mark


def clothesline():
    """Две верёвки на концах перекладин, поэтому одна ближе, другая дальше. Бельё провисает между прищепками."""
    ground = 117
    rnd = random.Random(9)
    c, s = Canvas(5 * CELL, 122), Scene(5 * CELL, 122, ground)
    for x in (5, 147):
        s.add(box(x, x + 7, 0, 103, 0, 6), WOOD_TONES, 0,
              (lambda left: lambda a, h, d, n: -1.0 * ((np.floor(a) == left + 3) & (h > 30) & (h < 62)) - 0.9 * (h < 7))(x))
        s.add(box(x + 1, x + 6, 103, 107, -5, 12), WOOD_TONES, 1.0)
        for i, tall in enumerate((2, 4, 1, 0, 0, 3, 5, 2, 3)):
            c.rect(x - 1 + i, ground - tall, x - 1 + i, ground, ("5b6f34", "4d6129", "68832e")[i % 3])

    def rope(x):
        return round(13 + 5 * (1 - ((x - 79.5) / 68) ** 2))

    for x in range(9, 151):
        c.dot(x, rope(x) - 12, "8a8178")
    for x in range(9, 151):
        c.dot(x, rope(x), "b5aa9d")

    # Верёвка обмотана вокруг конца перекладины
    for x in (6, 148):
        for r, k in ((rope(9), "b5aa9d"), (rope(9) - 12, "8a8178")):
            c.rect(x, r, x + 4, r, k)
            c.rect(x, r + 1, x + 4, r + 1, OAK_MID)

    def cloth(x0, w, h, tones, line, pins, cut=lambda i, j: True, inner=None, stripe=None, hem=1.5):
        """pins — где держат прищепки. Между ними край провисает, от каждой веером идут складки."""
        fill, light, dark = tones
        rays = [(p, slope, reach) for p in pins for slope, reach in ((-0.34, 0.4), (-0.12, 0.9), (0.16, 0.75), (0.38, 0.35))]

        def sag(i):
            before = [p for p in pins if p <= i]
            after = [p for p in pins if p > i]
            if not before or not after:
                return 0
            a, b = before[-1], after[0]
            return round(min(3, (b - a) / 7) * 4 * (i - a) * (b - i) / (b - a) ** 2)

        def end_at(i):
            return h + round(hem * math.sin(i / w * 5.2 + x0))

        for i in range(w):
            y0 = rope(x0 + i) + sag(i)
            for j in range(end_at(i) + 1):
                if not cut(i, j):
                    if inner and inner(i, j):
                        c.dot(x0 + i, y0 + j, shade(dark, 0.7))
                    continue
                is_edge = not (cut(i - 1, j) and cut(i + 1, j)) or i in (0, w - 1) or j == end_at(i) or not cut(i, j + 1)
                k = fill
                for p, slope, reach in rays:
                    off = i - (p + slope * j)
                    wide = 1 + j / h * 1.4
                    if j < h * reach:
                        k = dark if 0 <= off < wide else light if -wide <= off < 0 and k == fill else k
                if stripe and stripe(j, end_at(i)):
                    k = "c0b096" if k != dark else "9d8d75"
                c.dot(x0 + i, y0 + j, line if is_edge else light if j == 0 else k)
        for p in pins:
            c.rect(x0 + p, rope(x0 + p) - 2, x0 + p + 1, rope(x0 + p) + 3, "a87f50")
            c.dot(x0 + p + 1, rope(x0 + p) + 3, OAK)
        # Тень: чем ниже висит, тем плотнее, концы сходят на нет
        for i in range(w + 4):
            edge = min(i, w + 3 - i)
            size = min(2 + (h > 50) * 2, edge // 2 + 1) + (math.sin(i / 3.7) > 0.3)
            for k in range(size):
                if c.px[min(159, x0 + 2 + i), 113 + k][3] == 0:
                    c.dot(x0 + 2 + i, 113 + k, SHADOW)

    # Рукава свисают наискось, ворот дугой, за ним видна изнанка спинки
    def shirt(i, j):
        side = min(i, 31 - i)
        neck = 4 - ((i - 15.5) / 5) ** 2 * 4
        return side >= 7 and j >= max(0, neck) or side < 7 and (7 - side) <= j <= 20 - side // 2

    def trousers(i, j):
        return j < 12 or not 8 <= i <= 10 + (j > 30)

    cloth(20, 36, 62, ("b1a99f", "beb6ac", "98908a"), "5d5550", (3, 18, 32), hem=2)
    cloth(60, 32, 40, ("6f7d86", "7f8d95", "5c6971"), "333c42", (8, 22), shirt, lambda i, j: 9 <= i <= 22 and j >= 0)
    cloth(96, 19, 46, ("6a5a4c", "786857", "57493d"), "322821", (2, 15), trousers, hem=0.6)
    cloth(119, 22, 34, ("8c5f4c", "9a6d58", "764d3d"), "452b22", (2, 18), stripe=lambda j, end: end - 7 <= j <= end - 6 or j == end - 4)
    finish(c, s, "clothesline", back=20, skirt=16)


def vegetable_bed():
    """Грядка: ящик из досок, внутри земля готовой flower_bed_lv1 и готовая ботва. Растут внутри ящика, все разные."""
    ground = 87
    rnd = random.Random(17)
    source = find("flower_bed_lv1").crop((8, 13, 33, 57))
    c, s = Canvas(3 * CELL, 92), Scene(3 * CELL, 92, ground)

    def soil(x, h, d, n):
        tones = []
        for a, b in zip(x, d * solids.DEPTH):
            i, j = int(a) % 50, int(b) % 44
            r, g, b, _ = source.getpixel((i if i < 25 else 49 - i, 43 - j))
            tones.append("%02x%02x%02x" % (r, g, b))
        return np.zeros(x.shape), tones

    s.add(box(4, 92, 0, 13, 3, 57), ("311207",) * 6, mark=soil, seam=False)
    s.board(2, 94, 0, 16, 56, 59, WOOD_TONES, rnd, marks=2)
    for x in (2, 91):
        s.board(x, x + 3, 0, 15.6, 2, 57, WOOD_TONES, rnd, along="d", marks=0)
    s.board(1, 95, 8, 16, 0, 3, WOOD_TONES, rnd, marks=2, tone=0.1)
    s.board(1, 95, 0, 7.7, 0, 3, WOOD_TONES, rnd, marks=2, tone=-0.3)
    for x in (5, 90):
        for h in (4, 12):
            nail(c, ground, x, h, 0)
    im = finish(c, s, None, back=70, skirt=8)
    # Дальняя доска бросает тень на землю
    top = row(ground, 13, 55)
    darken(c, 5, top, 90, top + 2, 0.7)
    tops = [find(n) for n in ("potato_tops_1 1", "potato_tops_1 2", "potato_sprout_1 1")]
    flip = Image.Transpose.FLIP_LEFT_RIGHT
    short = tops[0].crop(tops[0].getbbox())
    low = Image.new("RGBA", (short.width, short.height - 9))
    low.alpha_composite(short.crop((0, 0, short.width, 16)), (0, 0))
    low.alpha_composite(short.crop((0, 25, short.width, short.height)), (0, 16))
    for plant, x, y in ((tops[2], 38, 42), (tops[0], 8, 53), (tops[1].transpose(flip), 60, 55), (low, 32, 66)):
        size = plant.crop(plant.getbbox()).width
        for r, (a, b) in enumerate(((-3, 6), (-5, 10), (-4, 9), (-1, 6))):
            darken(c, x + size // 2 + a, y - 2 + r, x + size // 2 + b, y - 2 + r, 0.66)
        put(c, plant, x, y)
    c.save("vegetable_bed")


def flower_clump(c, x, y, kind, rnd):
    """Куст цветов: у каждой головки свой стебель от земли, внизу пучок листьев."""
    dark, mid, light = "33451f", "4d6129", "8aa548"
    heads = []
    # Головки разнесены, чтобы не слипались
    for i, tall in enumerate(rnd.sample((8, 13, 19), 3 if kind != "daisy" else 2)):
        lean = (i - 1) * 5 + rnd.uniform(-1, 1)
        heads.append((round(x + lean), y - tall - (1 if heads and kind == "tulip" else 0)))
    for i in range(9):
        blade, lean = rnd.randint(3, 8), i - 4
        c.path([(x + lean // 2, y), (x + lean, y - blade)], (dark, mid, light)[i % 3])
    for hx, hy in sorted(heads, key=lambda p: p[1]):
        c.path([(hx, hy), ((hx + x) // 2, (hy + y) // 2), (x, y)], mid)
        c.dot((hx + x) // 2 + 1, (hy + y) // 2, light)
    for hx, hy in sorted(heads, key=lambda p: p[1]):
        if kind == "daisy":
            shape = ("..w.w..", ".wwwww.", "wwyyyww", ".wyoyw.", "swwowws", ".sswss.", "..s.s..") if (hx + hy) % 3 else (".w.w.", "wwwww", "swwws", ".yoy.", "..g..")
            tones = {"w": "ddd6cc", "s": "a39b92", "y": "d9a13a", "o": "b07a26", "g": mid}
        elif kind == "tulip":
            shape, tones = ("l.l.d", "lllmd", "lmmmd", ".mmd.", "..g.."), {"l": "c98a9e", "m": "a9637c", "d": "7d4358", "g": mid}
        else:
            shape, tones = (".l.", "lmm", "mld", "lmd", ".g."), {"l": "8fa3c4", "m": "677fa8", "d": "465a80", "g": mid}
        for j, line in enumerate(shape):
            for i, k in enumerate(line):
                if k != ".":
                    c.dot(hx - len(line) // 2 + i, hy - 2 + j, tones[k])


def flower_beds():
    """Клумбы: земля, вокруг сплошное кольцо готовых камней, внутри кусты цветов. Три разных, чтобы у соседей не повторялись."""
    stones = [find(n) for n in ("stone_small_1", "stone_small_2", "stone_small_3", "stone_1 1")]
    big = stones[3]
    soil = find("flower_bed_lv1").crop((9, 14, 32, 30))
    for number, plants in enumerate((("daisy", "tulip", "daisy", "bell"), ("tulip", "bell", "tulip", "tulip"), ("bell", "daisy", "daisy", "bell")), 1):
        rnd = random.Random(number * 7)
        c = Canvas(3 * CELL, 56)
        solid(c, lambda x, y: is_in_ellipse(x, y, 50, 46, 45, 10), SHADOW, lambda x, y: SHADOW)
        solid(c, lambda x, y: is_in_ellipse(x, y, 48, 43, 42, 9), "311207", lambda x, y: "%02x%02x%02x" % soil.getpixel((x % 23, (y * 3 // 2) % 16))[:3])
        ring, a = [], 0.0
        while a < 2 * math.pi - 0.1:
            ring.append((48 + 42 * math.cos(a), 45 + 8.5 * math.sin(a), len(ring)))
            # Камни вплотную: шаг по дуге около восьми пикселей
            a += 7.6 / math.hypot(42 * math.sin(a), 8.5 * math.cos(a) + 3)

        def lay(x, y, n):
            im = stones[(0, 1, 0, 2, 1, 1, 0, 2)[(n + number) % 8]] if n % 9 else big
            y += (0, 1, -1, 0, 1)[(n * 3 + number) % 5] * 0.8
            im = im if n % 2 else im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            im = im.crop(im.getbbox())
            put(c, im, max(0, min(95 - im.width, round(x - im.width / 2))), min(54, round(y + im.height / 2 - 1)))

        for x, y, n in sorted((p for p in ring if p[1] < 45), key=lambda p: p[1]):
            lay(x, y, n)
        spots = [(13 + i * 10.4 + rnd.uniform(-1, 1), (40, 48, 42, 49, 39, 47, 41)[i]) for i in range(7)]
        for i, (x, y) in enumerate(sorted(spots, key=lambda p: p[1])):
            flower_clump(c, round(x) + 3, y, plants[i % len(plants)], rnd)
        # Мелкие камешки под крупными закрывают щели, чтобы земля не высыпалась
        pebble = stones[2].crop(stones[2].getbbox())
        for k in range(24):
            a = math.pi * (k + 0.5) / 24
            put(c, pebble, round(48 + 42 * math.cos(a)) - 2, round(45 + 8.5 * math.sin(a)) + 1)
        for x, y, n in sorted((p for p in ring if p[1] >= 45), key=lambda p: p[1]):
            lay(x, y, n)
        c.has_top = True
        c.save(f"flower_bed_{number}")


def bricks(seed):
    """Кладка: на переде ряды по высоте, на верху — по глубине. Швы только там, где они есть у кирпича."""
    rnd = random.Random(seed)
    tone = {(r, k): rnd.choice((-0.6, -0.2, 0, 0, 0.4)) for r in range(40) for k in range(20)}

    def mark(x, h, d, n):
        out = np.zeros(x.shape)
        for i, (a, b, e, up) in enumerate(zip(x, h, d, n[1])):
            across = b if up < 0.7 else e * solids.DEPTH
            size = 5 if up < 0.7 else 7
            r = int((across + 100) // size)
            shift = 5 if r % 2 else 0
            k = int((a + shift) // 10)
            is_seam = int(across + 100) % size == 0 or int(a + shift) % 10 == 0
            out[i] = (-1.3 if up < 0.7 else -0.7) if is_seam else tone[r % 40, k] * (1 if up < 0.7 else 0.3)
        return out
    return mark


def chimney():
    """Кирпичная труба 60 на 45 см: сверху бетонная плита с гильзой, у основания жесть лежит на скате."""
    tones = BRICK_LINE, "5a3b34", "6d4a3f", "7d5449", "8f6557", "a07c6c"
    ground = 78
    c, s = Canvas(64, 84), Scene(64, 84, ground)
    wall, collar = bricks(3), bricks(5)
    s.add(box(7, 41, 0, 36, 3, 25), tones, 0, lambda x, h, d, n: wall(x, h, d, n) - 1.0 * (h > 31))
    s.add(box(5, 43, 36, 41, 1, 27), tones, -1.0, collar)
    # Оголовок — бетонная плита со свесом, из неё торчит керамическая гильза
    slab = "45403c", "5a544f", "6f6862", "847c75", "9a928a", "aaa29a"
    stain = lambda x, h, d, n: -0.9 * ((n[1] > 0.7) & (x > 17) & (x < 39 - (d > 16) * 2) & (d > 4) & (d < 18)) - 1.0 * ((n[1] < 0.5) & (np.floor(x) % 11 == 4) & (h > 41.5))
    s.add(box(3, 45, 41, 45, -1, 29), slab, 0, stain)
    clay = "4a2a22", "6b4034", "835043", "9a6353", "b07865", "bb8571"
    s.add(minus(box(15, 33, 45, 49, 8, 20), box(17, 31, 40, 60, 10, 18)), clay, 0)
    s.add(box(16, 32, 44, 46.5, 9, 19), ("120d0b",) * 6, seam=False)
    # Тень на скате: вправо вниз от основания, от оголовка шире
    for i in range(26):
        for k in range(17):
            x, y = 41 + k, 51 + i + k // 2
            if y < 80 and k < 15 + (i < 12) * 3 and x < 64:
                c.dot(x, y, (0, 0, 0, 0x48))
    shadow = c
    c = Canvas(64, 84)
    # Фартук: жесть лежит на скате, верхний отгиб на кирпиче, нижний край по черепице
    for x in range(4, 46):
        drop = 1 if (x // 4) % 2 else 0
        c.rect(x, ground - 5, x, ground + 2 + drop, METAL_LINE)
        c.rect(x, ground - 4, x, ground + 1 + drop, METAL_LOW if x > 38 else METAL)
        c.dot(x, ground - 4, METAL_HI)
        c.dot(x, ground - 1, METAL_LOW)
    for x in (4, 45):
        c.rect(x, ground - 5, x, ground + 2, METAL_LINE)
    c.rect(17, ground - 2, 18, ground + 1, "7d5a45")
    finish(c, s, None, back=45, skirt=0)
    shadow.im.alpha_composite(c.im)
    c.im = shadow.im
    c.save("chimney")


def roof_details():
    """Мансардное окно врезано в скат: вокруг жестяной оклад, стекло утоплено в раму. Антенна на хомуте, с растяжками."""
    c = Canvas(48, 64)
    end = top_px(96)
    # Тень рамы вдоль всей правой стороны и снизу
    c.rect(3, 3, 47, end + 9, SHADOW)
    for x in range(0, 46):
        wave = (0, 1, 1, 0)[x // 2 % 4]
        c.rect(x, 0, x, end + 6 + wave, METAL_LINE)
        c.rect(x, 1, x, end + 5 + wave, METAL_LOW)
    for x in (0, 45):
        c.rect(x, 0, x, end + 6, METAL_LINE)
    c.rect(1, 1, 44, 1, METAL_HI)
    c.rect(1, 2, 1, end + 4, METAL)
    # Рама — короб: перед ниже верха и темнее, от него тень на оклад
    c.rect(4, end + 2, 44, end + 4, "3a373a")
    c.rect(43, 4, 43, end + 1, METAL_LINE)
    c.framed(3, 2, 42, end + 3, METAL_LOW, METAL_LINE)
    c.rect(4, 3, 41, end, METAL)
    c.rect(4, end, 41, end, METAL_HI)
    c.rect(4, 3, 41, 3, METAL_HI)
    c.rect(4, 3, 4, end, METAL_HI)
    c.framed(7, 6, 38, end - 3, "4f626e", METAL_LINE)
    for y in range(7, end - 3):
        for x in range(8, 38):
            d = x + y
            if 32 <= d <= 38 or 41 <= d <= 42:
                c.dot(x, y, "71848f")
            if y < 9 or x < 9:
                c.dot(x, y, "36454e")
    c.rect(8, end - 2, 38, end - 2, METAL_HI)
    # Грязь намыло в углы, в середине чисто
    for x in range(9, 38):
        level = max(0, 5 - (x - 9) // 2, 4 - (37 - x) // 3)
        if level:
            c.rect(x, end - 4 - level + (x % 3 == 0), x, end - 4, "3d4a4c")
    for x, y, k in ((11, 6, "8a7a35"), (12, 6, "a5934a"), (13, 7, "8a7a35"), (12, 5, "6e6029"), (34, 5, "735031"), (35, 6, "8a6238"), (36, 6, "735031")):
        c.dot(x, end - y, k)
    c.has_top = True
    c.save("skylight")

    c = Canvas(48, 66)
    light, mid, dark = "a5a0a3", "6b6669", METAL_LINE
    # Опорная пластина прикручена к скату, мачта стоит в хомуте
    c.rect(18, 61, 34, 64, SHADOW)
    c.framed(14, 53, 32, 62, METAL_LOW, METAL_LINE)
    c.rect(15, 54, 31, 59, METAL)
    c.rect(20, 59, 28, 59, METAL_LOW)
    for x in (16, 30):
        c.dot(x, 57, METAL_LINE)
        c.dot(x, 56, METAL_HI)
    # Растяжки от общего кольца к крюкам на скате
    for x, y, d in ((5, 60, -1), (42, 60, 1)):
        c.path([(23 + 2 * d, 33), (x, y)], "4f4b4e")
        c.rect(x - 1, y, x + 2, y + 2, SHADOW)
        c.rect(x - 1, y - 1, x, y, METAL_LINE)
        c.dot(x - 1, y - 1, METAL_HI)
    for y in range(4, 60):
        c.dot(22, y, light)
        c.dot(23, y, mid)
        c.dot(24, y, dark)
    c.framed(20, 50, 26, 58, METAL, METAL_LINE)
    c.rect(21, 51, 25, 51, METAL_HI)
    c.rect(21, 31, 25, 33, METAL_LINE)
    c.rect(22, 32, 24, 32, METAL_HI)
    # Стрела
    c.rect(3, 14, 44, 14, light)
    c.rect(3, 15, 44, 15, mid)
    c.rect(3, 16, 44, 16, dark)
    # Прутья уходят вглубь: сверху видна их длина. Второй погнут, пятый обломан
    for i, x in enumerate(range(5, 44, 6)):
        reach = top_px(28 - i * 2) // 2 + 1
        near = 1 if i == 4 else reach
        for d in range(-reach, near + 1):
            bend = max(0, -d - 3) // 2 if i == 1 else 0
            c.dot(x + bend, 15 + d, light if d < 0 else mid)
            c.dot(x + 1 + bend, 15 + d, dark)
    c.framed(20, 12, 26, 18, METAL, METAL_LINE)
    c.rect(21, 13, 25, 13, METAL_HI)
    c.has_top = True
    c.save("antenna")


def greenery():
    """Готовая трава, но с опорой у земли: растёт у цоколя."""
    for i, source in enumerate(("grass_big_3", "grass_big_4", "grass_big_6", "grass_big_1")):
        im = grass.mute(source)
        im.crop(im.getbbox()).save(f"{draw.OUT}/tuft_{i}.png")


def house_shadow():
    """Дом стоит на земле: тень справа и под передней стеной, край рваный, как у травы."""
    rnd = random.Random(5)
    c = Canvas(40, 64)
    reach = 34
    for y in range(64):
        reach = min(38, max(31, reach + rnd.choice((-2, -1, 0, 1, 2)))) if y < 60 else 34
        c.rect(0, y, reach, y, SHADOW)
    c.save("house_shadow_side", flat="тень")
    c = Canvas(64, 12)
    reach = 8
    for x in range(64):
        reach = min(11, max(6, reach + rnd.choice((-1, 0, 0, 1)))) if x < 60 else 8
        c.rect(x, 0, x, reach, SHADOW)
    c.save("house_shadow_front", flat="тень")


def porch_shadows():
    """Входной тамбур приткнут к длинной стене пятиэтажки. Слева от дома угол между ними темнеет, справа на тамбур падает тень дома."""
    height = 400  # ровно до дальнего края крыши тамбура
    c = Canvas(12, height)
    for x, alpha in enumerate((0x0E, 0x0E, 0x0E, 0x0E, 0x1E, 0x1E, 0x1E, 0x1E, 0x34, 0x34, 0x34, 0x50)):
        c.rect(x, 0, x, height - 1, (0, 0, 0, alpha))
    c.save("porch_shadow_corner", flat="тень")
    c = Canvas(34, height)
    c.rect(0, 0, 33, height - 1, SHADOW)
    c.save("porch_shadow_cast", flat="тень")


def eaves_shadow():
    c = Canvas(CELL, 12)
    for y in range(12):
        c.rect(0, y, CELL - 1, y, (0, 0, 0, 0x50 if y < 7 else 0x28))
    c.save("eaves_shadow", flat="тень")


if __name__ == "__main__":
    roofs()
    facades()
    porch()
    lantern()
    numbers()
    fences()
    mailbox()
    bench()
    barrel()
    firewood.woodpile()
    dog_house()
    clothesline()
    vegetable_bed()
    flower_beds()
    chimney()
    roof_details()
    greenery()
    house_shadow()
    eaves_shadow()
    porch_shadows()

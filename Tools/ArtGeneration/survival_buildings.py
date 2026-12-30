"""Самодельные постройки поселенцев: печка, вентилятор, лампа, зарядка, вода и прочее.

Запуск из корня: python Tools/ArtGeneration/survival_buildings.py [имя ...]. Собирается телами, см. solids.py."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import pixels
import draw
from courtyard import FLAT, clean, drum, picker, rod, tones
from solids import DEPTH, Scene, both, box, minus, post, rod_d
from yard import IRON_TONES, WOOD_TONES, shade

OUT = os.environ.get("BUILDINGS_OUT", "Assets/Sprites/Generated/Buildings")
RUSTY = tones("7a5646")
DARK = tones("4a4b50")
STEEL = tones("8b8f93")
CABLE = "17171a", "222226", "2b2b30", "35353a", "404046", "4a4a50"
FIRE = "7a2a18", "b8481c", "dd7a26", "f0b040", "f9e08a"


def save(im, name, ground=None, middle=None):
    """Опора снизу посередине клетки: на строке земли."""
    middle = im.width / 2 if middle is None else middle
    low = 0 if ground is None else (im.height - ground) / im.height
    pixels.save(im, f"{OUT}/{name}.png", pivot=(round(middle / im.width, 5), round(low, 5)))


def glow(im, cells):
    """Свечение поверх пустого и поверх рисунка: (x, y) -> цвет с прозрачностью."""
    layer = Image.new("RGBA", im.size)
    for p, c in cells.items():
        if 0 <= p[0] < im.width and 0 <= p[1] < im.height:
            layer.putpixel(p, c)
    out = im.copy()
    out.alpha_composite(layer)
    return out


# ---------- Печка из бочки ----------

def stove(name, is_on):
    w, h, ground = 40, 74, 68
    s = Scene(w, h, ground)
    cx, cd = 20, 15
    for x, d in ((11, 10), (29, 10), (20, 21)):
        s.add(post(x, d, 1.8, 0, 7), IRON_TONES)

    def barrel(x, y, d, n):
        front, top = n[1] < 0.5, n[1] > 0.7
        rust = (y < 9.5 + 1.5 * np.sin(x * 0.7)) & front
        burnt = top & (np.hypot(x - cx, (d - cd - 2) / FLAT) < 8)
        return [(rust, RUSTY[1]), (front & (np.floor(y) == 27), RUSTY[5]), (front & (np.floor(y) == 26), RUSTY[1]), (burnt, RUSTY[1])]
    s.add(drum(cx, cd, 13, 6, 36), RUSTY, 0, picker(barrel))
    # Дверца вырезана из такой же бочки, поэтому выгнута вместе с ней
    s.add(both(drum(cx, cd - 1, 13, 6, 36), box(cx - 7, cx + 7, 11, 23, 0, 20)), DARK)
    s.add(both(drum(cx, cd - 1.6, 13, 6, 36), box(cx - 4.5, cx + 4.5, 13, 20.5, 0, 20)), DARK, 0, picker(lambda x, y, d, n: [(np.ones(x.shape, bool), "1b1514")]), seam=False, casts=False)
    s.add(drum(cx, cd + 2, 5, 35, 38), DARK, 0.4)
    s.add(drum(cx, cd + 2, 3.6, 36, 49), DARK)
    im = clean(s.render())
    px = im.load()
    ty = round(ground - 49 - DEPTH * (cd + 2))
    for x in range(cx - 2, cx + 2):
        px[x, ty - 1] = px[x, ty] = (22, 19, 20, 255)
    # Топка и ручка дверцы
    left, right = cx - 4, cx + 3
    rows = [y for y in range(h) if px[cx, y][:3] == (0x1b, 0x15, 0x14)]
    top, low = rows[0], rows[-1]
    for y in range(top, low + 1):
        for x in range(left, right + 1):
            px[x, y] = pixels.color("1b1514")
    for x in range(left, right + 1):
        px[x, low + 1] = pixels.color("55565c")
    for y in (top + 3, top + 4):
        px[cx + 5, y] = pixels.color("a3a5a8")
    if is_on:
        for x, tall in enumerate((2, 4, 6, 5, 7, 5, 4, 2), left):
            for k in range(tall):
                px[x, low - k] = pixels.color(FIRE[4] if k < tall - 4 else FIRE[3] if k < tall - 2 else FIRE[2] if k < tall - 1 else FIRE[1])
        warm = {}
        for y in range(top - 8, low + 16):
            for x in range(cx - 14, cx + 14):
                if px[x, y][3] == 0 or left <= x <= right and top <= y <= low:
                    continue
                far = math.hypot(max(left - x, 0, x - right), 1.2 * max(top - y, 0, y - low))
                if far < 8:
                    warm[x, y] = (0xF0, 0x80, 0x28, 95 if far < 2 else 60 if far < 4.5 else 28)
        im = glow(im, warm)
    else:
        # Остывшая зола
        for x, tall in enumerate((1, 1, 2, 2, 1, 1), left + 1):
            for k in range(tall):
                px[x, low - k] = pixels.color("5b5452" if k == tall - 1 else "443e3d")
    save(im, name, ground, cx)


# ---------- Вентилятор ----------

def fan(name, turn):
    w, h, ground = 40, 68, 62
    s = Scene(w, h, ground)
    cx, ch, cd = 20, 34, 10
    paint = tones("9fa59b")
    s.add(drum(cx, cd + 3, 9, 0, 3), paint)
    s.add(post(cx, cd + 3, 1.8, 3, ch - 8), STEEL)
    s.add(rod_d(cx, ch, 4.5, cd + 3, cd + 12), paint)

    def ring(d, r=14.0, thick=1.3):
        return lambda x, y, q: np.hypot(np.hypot(x - cx, y - ch) - r, q - d) - thick
    s.add(ring(cd + 2, 13.4), STEEL, -0.8)
    s.add(ring(cd - 2), STEEL, 0.5)

    def blades(x, y, d):
        r, a = np.hypot(x - cx, y - ch), np.arctan2(y - ch, x - cx)
        # Лопасть загнута по ходу
        off = np.abs((a - turn - r * 0.05 + math.pi / 3) % (2 * math.pi / 3) - math.pi / 3)
        return np.maximum(np.maximum(r - 11.8, (off - 0.62) * r), np.abs(d - cd - 1) - 1)
    s.add(blades, tones("6f8794"), 0.2)
    s.add(rod_d(cx, ch, 3, cd - 3, cd + 2), paint, 0.4)
    im = clean(s.render())
    px = im.load()
    y0 = ground - ch - DEPTH * (cd - 2)
    for k in range(8):
        a = math.pi * (k + 0.5) / 4
        for step in range(8, 27):
            x, y = math.floor(cx + math.cos(a) * step / 2), math.floor(y0 - math.sin(a) * step / 2)
            px[x, y] = pixels.color("a9adaf" if math.sin(a) > 0 else "8b8f93")
    save(im, name, ground, cx)


# ---------- Фитолампа ----------

def phytolamp(name, is_on):
    w, h, ground = 40, 74, 68
    s = Scene(w, h, ground)
    cx, cd = 20, 20
    s.add(drum(cx, cd, 8, 0, 3), DARK)
    s.add(post(cx, cd, 1.8, 3, 48), STEEL)
    s.add(rod_d(cx, 47, 1.8, 10, cd + 1), STEEL)
    s.add(box(5, 35, 41, 46, 5, 17), tones("8f9295"))
    s.add(box(16, 24, 46, 49, 9, 15), DARK)
    im = clean(s.render())
    px = im.load()
    y = round(ground - 41 - DEPTH * 5)
    for x in range(6, 34):
        # Диоды по нижнему краю красные и синие, вместе дают лиловый
        is_diode = x % 4 in (0, 1)
        px[x, y - 1] = pixels.color(("f7c9ff" if is_diode else "d06cf0") if is_on else "5d4a63" if is_diode else "3d3a42")
    if is_on:
        light = {}
        for yy in range(y + 1, ground + 1):
            for x in range(w):
                # На полу круглое пятно, стойка подсвечена
                pool = math.hypot((x + 0.5 - cx) / 19, (yy + 0.5 - ground + 10) / 9.5)
                is_stem = px[x, yy][3] == 255
                if pool < 1 or is_stem:
                    light[x, yy] = (0xD0, 0x6C, 0xF0, 84 if pool < 0.6 else 56 if pool < 1 or yy < y + 8 else 34)
        im = glow(im, light)
    save(im, name, ground, cx)


# ---------- Зарядная станция ----------

def charging_dock():
    w, h, ground = 36, 70, 64
    s = Scene(w, h, ground)

    # Площадка, на которую встаёт робот: две латунные полосы контактов
    def plate(x, y, d, n):
        strip = (n[1] > 0.7) & (((x > 8) & (x < 12)) | ((x > 24) & (x < 28))) & (d > 3) & (d < 15)
        return [(strip, "b8965a"), (strip & (d < 4.3), "7d6239")]
    s.add(box(3, 33, 0, 3, 0, 30), DARK, 0, picker(plate))
    s.add(box(8, 28, 3, 38, 19, 29), tones("6d7d78"))
    s.add(box(11, 25, 38, 40, 21, 27), DARK)
    im = clean(s.render())
    c = pixels.Sheet(w, h)
    face = round(ground - 38 - DEPTH * 19)
    c.rect(11, face + 4, 20, face + 11, "22282a")
    c.rect(12, face + 5, 19, face + 10, "2f5a48")
    for x, tall in ((13, 2), (15, 3), (17, 4)):
        c.rect(x, face + 10 - tall, x + 1, face + 9, "7fd79c")
    c.rect(23, face + 5, 24, face + 6, "7fe08f")
    c.rect(23, face + 9, 24, face + 10, "7a3a30")
    # Провод висит на крюке петлёй, вилка на конце
    c.rect(13, face + 15, 15, face + 16, "a3a5a8")
    for r, k in ((6.4, CABLE[1]), (5.4, CABLE[5]), (4.4, CABLE[1])):
        for a in range(0, 360, 4):
            x, y = 14.5 + r * 0.72 * math.cos(math.radians(a)), face + 22 + r * math.sin(math.radians(a))
            if y > face + 16:
                c.dot(math.floor(x), math.floor(y), k)
    c.line([(19, face + 22), (22, face + 23), (23, face + 25)], CABLE[1], 2)
    c.rect(22, face + 26, 25, face + 30, CABLE[1])
    c.rect(23, face + 26, 24, face + 29, "d0a84a")
    c.dots("c9ccce", (22, face + 31), (25, face + 31))
    im.alpha_composite(c.image())
    save(im, "charging_dock", ground)


# ---------- Утеплённое окно ----------

def window_insulated():
    """То же окно изнутри: плёнка на раме под скотчем, на подоконнике свёрнутое одеяло."""
    c = pixels.Sheet(92, 102)
    # Плёнка мутная, с косыми заломами от натяжения
    for y in range(6, 82):
        for x in range(8, 84):
            fold = (x * 0.8 + y * 0.6) % 31
            c.dot(x, y, (0xD6, 0xDD, 0xDC, 118) if fold < 2 or 14 < fold < 15.5 else (0xC2, 0xCB, 0xCB, 88))
    tape, high, low = "a88f62", "bfa677", "8a7450"
    for y0, y1 in ((3, 7), (78, 82)):
        c.rect(5, y0, 86, y1, tape)
        c.row(y0, 5, 86, high)
        c.row(y1, 5, 86, low)
    for x0 in (5, 82):
        c.rect(x0, 3, x0 + 4, 82, tape)
        c.col(x0, 4, 81, high)
        c.col(x0 + 4, 4, 81, low)
    # Скотч клеили кусками: стыки в разных местах
    for x in (31, 64):
        c.col(x, 4, 7, low)
    for y in (34, 57):
        c.row(y, 6, 9, low)
    # Одеяло скатано валиком и лежит на подоконнике
    blanket = "2f3a45", "44525f", "52626f", "61727f", "728391"
    top, bottom = 71, 88
    for x in range(3, 89):
        bulge = round(1.1 * math.sin(x / 9) + 0.8 * math.sin(x / 4.1 + 1))
        for y in range(top - bulge, bottom + 1):
            t = (y - top + bulge) / (bottom - top + bulge)
            k = blanket[4] if t < 0.28 else blanket[3] if t < 0.55 else blanket[2] if t < 0.8 else blanket[1]
            if (x - 3 + round(t * 3)) % 17 in (0, 1, 2):
                k = shade("a98f86", 1.12 if t < 0.28 else 1 if t < 0.55 else 0.85 if t < 0.8 else 0.7)
            if y == top - bulge or y == bottom or x in (3, 88):
                k = blanket[0]
            c.dot(x, y, k)
    base = Image.open("Assets/Sprites/Generated/Furniture/window_inside.png").convert("RGBA")
    base.alpha_composite(c.image())
    pixels.save(base, f"{OUT}/window_insulated.png", pivot=(0, -0.372549))


# ---------- Вода ----------

WATER = "2b3f49", "34505c", "3d5e6b", "466c79", "50798a", "7fa3ad"


def water(cx, cd, r, light=0):
    """Поверхность воды: у дальнего края тень борта, два коротких блика."""
    def rule(x, y, d, n):
        a, b = x - cx, (d - cd) / FLAT
        return [(np.ones(x.shape, bool), WATER[4]), (np.hypot(a, b + r * 0.3) > r * 0.95, WATER[2]),
                ((np.floor(d * DEPTH) == math.floor((cd - r * 0.16) * DEPTH)) & (a > -r * 0.6) & (a < -r * 0.05), WATER[5]),
                ((np.floor(d * DEPTH) == math.floor((cd + r * 0.1) * DEPTH)) & (a > r * 0.1) & (a < r * 0.45), WATER[5])]
    return picker(rule)


def water_basin():
    """Эмалированный таз."""
    w, h, ground = 40, 34, 29
    s = Scene(w, h, ground)
    cx, cd = 20, 12
    enamel = tones("b9beba")
    outer, hole = drum(cx, cd, 12, 0, 11, 16), drum(cx, cd, 10, 1, 12, 13.6)
    s.add(minus(outer, hole), enamel, 0, picker(lambda x, y, d, n: [(y > 9.6, "4b6484")]), line="4d5558")
    s.add(drum(cx, cd, 10, 1, 7, 12.4), WATER, 0, water(cx, cd, 12.4), casts=False, seam=False)
    save(clean(s.render()), "water_basin", ground, cx)


def water_tank():
    """Бак 1 × 1 м: короб из досок на стойках, внутри плёнка, снизу кран."""
    w, h, ground = 72, 88, 82
    s, rnd = Scene(w, h, ground), random.Random(5)
    x0, x1, d1, high = 6, 66, 58, 26
    film = tones("9fb0b2")
    for k in range(3):
        s.board(x0, x1, 1 + k * 8, 9 + k * 8, 0, 3, WOOD_TONES, rnd, tone=(0.3, 0.6, 0.4)[k])
        s.board(x0, x1, 1 + k * 8, 9 + k * 8, d1 - 3, d1, WOOD_TONES, rnd)
    for x in (x0, x1 - 3):
        s.board(x, x + 3, 1, 25, 3, d1 - 3, WOOD_TONES, rnd, along="d")
    # Плёнка перекинута через борта и прижата рейками
    for a in ((x0 + 3, x1 - 3, 1, 25.6, 3, 4.5), (x0 + 3, x1 - 3, 1, 25.6, d1 - 4.5, d1 - 3), (x0 + 3, x0 + 4.5, 1, 25.6, 3, d1 - 3), (x1 - 4.5, x1 - 3, 1, 25.6, 3, d1 - 3)):
        s.add(box(*a), film, 0, merge="film")

    def ripple(x, y, d, n):
        line = lambda at, a, b: (np.floor(d * DEPTH) == math.floor(at * DEPTH)) & (x > a) & (x < b)
        return [(np.ones(x.shape, bool), WATER[4]), ((d > d1 - 12) | (x < x0 + 8), WATER[3]), (d > d1 - 7, WATER[2]),
                (line(38, 26, 40) | line(24, 40, 52) | line(16, 20, 27), WATER[5])]
    s.add(box(x0 + 4.5, x1 - 4.5, 1, 20, 4.5, d1 - 4.5), WATER, 0, picker(ripple), casts=False, seam=False)
    for x in (x0 - 2, x1 - 3):
        for d in (-2, d1 - 3):
            s.board(x, x + 5, 0, high + 2, d, d + 5, WOOD_TONES, rnd, along="h", tone=0.3)
    s.board(33, 38, 0, high, -2, 1, WOOD_TONES, rnd, along="h", tone=0.3)
    # Кран
    brass = tones("a08a55")
    s.add(rod_d(22, 14, 1.8, -5, 0), brass, casts=False)
    s.add(post(22, -4, 1.6, 9.5, 15), brass, casts=False)
    s.add(box(19, 25, 15.5, 17, -5, -3), tones("8a3f38"), casts=False)
    save(s.render(), "water_tank", ground)


# ---------- Осушитель ----------

def dehumidifier():
    """Агрегат от холодильника на доске: мотор, за ним решётка, по трубке вода капает в ведро."""
    w, h, ground = 40, 66, 60
    s, rnd = Scene(w, h, ground), random.Random(3)
    s.board(3, 37, 0, 3, 0, 27, WOOD_TONES, rnd, tone=0)
    black = tones("47494f")

    def grille(x, y, d, n):
        front = n[1] < 0.5
        inside = front & (x > 7) & (x < 33) & (y > 6) & (y < 34)
        return [(inside, "2c2d31"), (inside & (np.floor(x) % 4 == 1), "4a4c52"), (inside & (np.floor(y) % 5 == 0), "8b6248"), (inside & (np.floor(y) % 5 == 1), "b07c58")]
    s.add(box(5, 35, 3, 37, 22, 26), black, 0, picker(grille))
    s.add(drum(13, 11, 8, 3, 12), black, 0.5)
    s.add(drum(13, 11, 8, 12, 16, 5.5), black, 0.8, seam=False)
    s.add(rod((13, 16, 11), (13, 22, 11), 1.2), tones("a8734f"), merge="copper")
    s.add(rod((13, 22, 11), (13, 22, 22), 1.2), tones("a8734f"), merge="copper")
    zinc = tones("90979a")
    s.add(minus(drum(28, 9, 6, 3, 15, 8), drum(28, 9, 5, 4, 16, 7)), zinc, 0.4)
    s.add(drum(28, 9, 5, 4, 11, 6.3), WATER, 0, water(28, 9, 6.3), casts=False, seam=False)
    s.add(rod((30, 24, 23), (30, 23, 13), 1.2), tones("8fa0a4"))
    im = clean(s.render())
    save(im, "dehumidifier", ground)


# ---------- Граммофон ----------

def gramophone():
    w, h, ground = 40, 86, 80
    s, rnd = Scene(w, h, ground), random.Random(9)
    for k in range(2):
        s.board(4, 36, k * 8, 8 + k * 8, 0, 24, WOOD_TONES, rnd, tone=(-0.2, 0.1)[k])
    for x in (4, 32):
        s.board(x, x + 4, 0, 16, -1, 1, WOOD_TONES, rnd, along="h", tone=0.3)
    case = tones("6b4437")
    s.add(box(8, 32, 16, 25, 3, 22), case)
    s.add(box(7, 33, 16, 18, 2, 23), case, 0.3)

    def record(x, y, d, n):
        r = np.hypot(x - 18, (d - 11) / FLAT)
        return [(r < 9, "232226"), ((r > 5.5) & (r < 6.5), "34333a"), (r < 3, "a8553f"), (r < 0.9, "d8cdb8")]
    s.add(drum(18, 11, 8.5, 25, 26), CABLE, 0, picker(record))
    s.add(rod((32, 21, 11), (36, 21, 11), 1), STEEL)
    s.add(rod((36, 21, 11), (36, 25, 11), 1), STEEL)
    brass = tones("b08d4c")
    # Раструб: от колена сзади вверх и к зрителю, раскрывается колоколом
    a, b = np.array((28, 38, 19.0)), np.array((17, 53, 7.0))
    size = np.linalg.norm(b - a)
    way = (b - a) / size

    def horn(grow, start=0.0):
        def f(x, y, d):
            p = (x - a[0], y - a[1], d - a[2])
            t = p[0] * way[0] + p[1] * way[1] + p[2] * way[2]
            off = np.sqrt(np.maximum(0, p[0] ** 2 + p[1] ** 2 + p[2] ** 2 - t * t))
            u = np.clip(t / size, 0, 1)
            return np.maximum((off - (2 + 11 * u ** 2.2 - grow)) * 0.7, np.maximum(start - t, t - size - grow))
        return f
    s.add(rod((28, 25, 19), a, 1.8), brass, merge="horn")

    def bell(x, y, d, n):
        """Раскрыв смотрит на зрителя: внутри к середине темнее, по краю светлый кант."""
        p = (x - b[0], y - b[1], d - b[2])
        t = p[0] * way[0] + p[1] * way[1] + p[2] * way[2]
        off = np.sqrt(np.maximum(0, p[0] ** 2 + p[1] ** 2 + p[2] ** 2 - t * t))
        mouth = t > -0.9
        return [(mouth, "dcbd78"), (mouth & (off < 11.4), "a98546"), (mouth & (off < 8.6), "8a6a36"), (mouth & (off < 5.8), "5e4526"), (mouth & (off < 3), "2f2318")]
    s.add(horn(0), brass, 0, picker(bell), merge="horn")
    im = clean(s.render())
    save(im, "gramophone", ground)


# ---------- Витрина ----------

def artifact_showcase():
    w, h, ground = 72, 78, 72
    s, rnd = Scene(w, h, ground), random.Random(2)
    x0, x1, d1, low, high = 5, 67, 27, 17, 46
    def doors(x, y, d, n):
        front = n[1] < 0.5
        return [(front & (np.floor(x) == 36), WOOD_TONES[0]), (front & (np.abs(x - 36.5) > 2) & (np.abs(x - 36.5) < 4) & (np.floor(y) == 10), "a3a5a8")]
    s.add(box(x0, x1, 2, low, 0, d1), WOOD_TONES, 0.3, picker(doors))
    s.add(box(x0 + 1, x1 - 1, 0, 2, 1, d1), WOOD_TONES, -1)
    s.add(box(x0 + 3, x1 - 3, low, low + 1.5, 3, d1 - 3), tones("6d4650"), casts=False)
    for x in (x0 + 1, x1 - 1):
        for d in (1.2, d1 - 1.2):
            s.add(box(x - 1.1, x + 1.1, low, high, d - 1.1, d + 1.1), STEEL, merge="frame")
    for d in (1.2, d1 - 1.2):
        s.add(box(x0, x1, high - 2, high, d - 1.1, d + 1.1), STEEL, 0.3, merge="frame")
    for x in (x0 + 1, x1 - 1):
        s.add(box(x - 1.1, x + 1.1, high - 2, high, 0, d1), STEEL, 0.3, merge="frame")
    im = clean(s.render())
    # Стекло: крышка светлее, на передней стенке два косых блика
    front_top, front_low, back = round(ground - high + 1), round(ground - low - 1), round(ground - high - DEPTH * d1 + 2)
    glass = {}
    px = im.load()
    steel = {pixels.color(k) for k in STEEL}
    for y in range(back, front_low):
        for x in range(x0 + 2, x1 - 2):
            if px[x, y] in steel:
                continue
            if y < front_top - 1:
                glass[x, y] = (0xD2, 0xE2, 0xE4, 84)
            else:
                k = (x + y * 0.8) - (front_top * 0.8 + 16)
                glass[x, y] = (0xE4, 0xF0, 0xF0, 105) if 0 < k < 5 or 8 < k < 10 else (0xA9, 0xC4, 0xC8, 48)
    save(glow(im, glass), "artifact_showcase", ground)


# ---------- Занавески ----------

BLANKET = {"line": "2b2f33", "dark": "49525a", "low": "58646d", "mid": "667580", "hi": "788893"}
STRIPE = {"49525a": "6f4a42", "58646d": "85594f", "667580": "986a5e", "788893": "a97c6e"}


def pegs(c, places, rope, top):
    """Прищепки держат край одеяла на верёвке."""
    for x in places:
        c.rect(x, rope - 2, x + 2, top + 3, "4a3826")
        c.rect(x + 1, rope - 1, x + 1, top + 2, "b08d5e")
        c.rect(x, rope, x + 2, rope, "8a8f92")


def blanket_curtain(name, w, inner):
    """Одеяло на верёвке в проёме. Размер и опора как у наличника door_frame, только ширина своя."""
    c = draw.Canvas(w, 133)
    old, draw.CURTAIN = draw.CURTAIN, {**draw.CURTAIN, **BLANKET}
    left, right = (w - inner) // 2 + 1, (w + inner) // 2 - 2
    rnd = random.Random(w)
    count = round(inner / 9)
    line = lambda spread: [left] + [round(left + (right - left) * k / count + rnd.uniform(-spread, spread)) for k in range(1, count)] + [right]
    top_edges, low_edges = line(1.5), line(3)
    draw.drape(c, 0, 13, 126, top_edges, low_edges)
    draw.CURTAIN = old
    # Две полосы понизу идут за волной подола
    px = c.im.load()
    swap = {pixels.color(a): pixels.color(b) for a, b in STRIPE.items()}
    for x in range(w):
        column = [y for y in range(133) if px[x, y][3]]
        if not column:
            continue
        for back in (*range(8, 14), *range(17, 19)):
            y = max(column) - back
            px[x, y] = swap.get(px[x, y], px[x, y])
    sheet = pixels.Sheet(w, 133)
    middle = w / 2
    sag = lambda x: 9 + round(2.4 * (1 - ((x - middle) / (inner / 2)) ** 2))
    for x in range(left - 2, right + 3):
        y = sag(x)
        sheet.dot(x, y, "b7a582")
        sheet.dot(x, y + 1, "5b4c36")
    pegs(sheet, [(a + b) // 2 - 1 for a, b in zip(top_edges, top_edges[1:])][::2] + [right - 5], 10, 13)
    # Гвозди в косяках
    for x in (left - 3, right + 2):
        sheet.rect(x, 7, x + 1, 10, "2f2b2d")
        sheet.dot(x, 7, "8a8588")
    c.im.alpha_composite(sheet.image())
    pixels.save(c.im, f"{OUT}/{name}.png", pivot=(0, 0.060150377))


def curtain_side():
    """То же одеяло в боковой стене: висит вглубь, поэтому видны ближний край и волна верхней кромки."""
    w, h, ground = 32, 186, 182
    c = pixels.Sheet(w, h)
    tall, deep = 112, 60
    wave = lambda d: 2.6 * math.sin(d / 3.1) + 0.8 * math.sin(d / 7.3)
    front = "hi", "hi", "mid", "mid", "mid", "low", "low", "dark", "dark"
    cells = set()
    for d in range(deep, -1, -1):
        x, slope = 16 + wave(d), wave(d + 1) - wave(d - 1)
        shift = round(d * 0.98)
        top = ground - tall - shift
        for y in range(top, ground - shift):
            up = ground - shift - y
            for k in range(-4, 5):
                tone = "hi" if y < top + 2 else front[k + 4] if d == 0 else "low" if slope < 0 else "dark"
                paint = BLANKET[tone]
                if 8 <= up < 14 or 17 <= up < 19:
                    paint = STRIPE[paint] if d < 16 else paint
                c.dot(round(x + k), y, paint)
                cells.add((round(x + k), y))
    c.edge(cells, BLANKET["line"], BLANKET["line"])
    # Верёвка идёт над кромкой, прищепки сидят на ней
    for d in range(-6, deep + 6):
        y = ground - tall - 3 - round(d * 0.98)
        c.dot(16, y, "b7a582")
        c.dot(17, y, "5b4c36")
    for d in (4, 22, 40, 56):
        y = ground - tall - round(d * 0.98)
        c.rect(15, y - 5, 18, y + 1, "4a3826")
        c.rect(16, y - 4, 17, y, "b08d5e")
    # Гвозди в торцах проёма, спереди и сзади
    for y in (ground - tall + 3, ground - tall - 7 - round((deep + 4) * 0.98)):
        c.rect(15, y, 18, y + 2, "2f2b2d")
        c.rect(16, y, 17, y, "8a8588")
    im = c.image()
    save(im, "curtain_side", ground, 16)


ITEMS = {"stove_off": lambda: stove("stove_off", False), "stove_on": lambda: stove("stove_on", True),
         **{f"fan_{i}": (lambda i=i: fan(f"fan_{i}", 0.3 - i * math.pi * 2 / 9)) for i in range(3)},
         "phytolamp_off": lambda: phytolamp("phytolamp_off", False), "phytolamp_on": lambda: phytolamp("phytolamp_on", True),
         "charging_dock": charging_dock, "window_insulated": window_insulated,
         "water_basin": water_basin, "water_tank": water_tank, "dehumidifier": dehumidifier, "gramophone": gramophone,
         "artifact_showcase": artifact_showcase, "curtain_door": lambda: blanket_curtain("curtain_door", 74, 64),
         "curtain_arch": lambda: blanket_curtain("curtain_arch", 106, 96), "curtain_side": curtain_side}

if __name__ == "__main__":
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()

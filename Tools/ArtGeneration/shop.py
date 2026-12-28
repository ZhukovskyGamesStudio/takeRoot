"""Продуктовый магазин: полки с товаром, прилавок, холодильная витрина, холодильник с напитками, дверь, вывеска.

Запуск из корня: python Tools/ArtGeneration/shop.py [shelves counter fridge cooler door sign supermarket]"""
import os
import random
import sys
import numpy as np
import draw
from courtyard import finish, tones
from draw import Canvas, top_px
from garages import fit_opening
from solids import Scene, box
from street import GOODS, hexed, shine, text_mask
from yard import CELL

OUT = "Assets/Sprites/Generated/Street"
ENAMEL, STEEL_EDGE, DARK, GLASS = "aaaca6", "9b9a93", "33322f", "2b3234"
TAG = "cfc6a8"


def painted(cells):
    """Рисунок на передней стенке: словарь (столбец, высота от пола) → цвет."""
    def mark(x, y, d, n):
        out = np.full(x.shape, None, object)
        a, b = np.floor(x), np.floor(y)
        for i in np.where(n[2] < -0.6)[0]:
            out[i] = cells.get((int(a[i]), int(b[i])))
        return np.zeros(x.shape), list(out)
    return mark


def fill(cells, x0, x1, y0, y1, tone):
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            cells[x, y] = tone


def thing(cells, x, y, kind, base):
    """Один товар. Возвращает ширину. Справа и снизу темнее, сверху светлее."""
    k = [hexed(t) for t in tones(base)]
    w, h = {"tin": (7, 8), "box": (9, 13), "bottle": (5, 15), "jar": (7, 10), "bag": (9, 11), "loaf": (11, 7), "pack": (8, 6), "big": (8, 15)}[kind]
    fill(cells, x, x + w - 1, y, y + h - 1, k[3])
    fill(cells, x + w - 1, x + w - 1, y, y + h - 1, k[1])
    fill(cells, x, x + w - 1, y, y, k[1])
    fill(cells, x, x + w - 2, y + h - 1, y + h - 1, k[5])
    if kind == "tin":
        fill(cells, x, x + w - 1, y + h - 1, y + h - 1, "b0aea6")
        fill(cells, x, x + w - 2, y + 3, y + 4, "c4bba6")
    elif kind in ("box", "pack"):
        fill(cells, x + 2, x + w - 3, y + h // 2 - 1, y + h // 2 + 1, "c4bba6")
    elif kind in ("bottle", "big"):
        neck = 1 if kind == "bottle" else 2
        for i in range(h - 5, h):
            for j in list(range(neck)) + list(range(w - neck, w)):
                cells.pop((x + j, y + i), None)
        fill(cells, x + neck, x + w - 1 - neck, y + h - 2, y + h - 1, "a5503f")
        fill(cells, x, x + w - 2, y + 3, y + 6, "c4bba6")
    elif kind == "jar":
        fill(cells, x, x + w - 1, y + h - 2, y + h - 1, "8f7a45")
        fill(cells, x + 1, x + w - 3, y + 3, y + 5, "c4bba6")
    elif kind == "bag":
        fill(cells, x + 1, x + w - 3, y + 4, y + 6, "c4bba6")
        cells.pop((x, y + h - 1)), cells.pop((x + w - 1, y + h - 1))
    elif kind == "loaf":
        for dx, dy in ((0, h - 1), (w - 1, h - 1), (0, h - 2), (w - 1, h - 2)):
            cells.pop((x + dx, y + dy), None)
        # Корка светлее сверху, на части буханок два косых надреза
        fill(cells, x + 1, x + w - 2, y + h - 2, y + h - 2, k[5])
        fill(cells, x + 1, x + w - 2, y + h - 3, y + h - 3, k[4])
        for i in (3, 7) if (x // 13 + y // 22) % 3 else ():
            for j in range(3):
                cells[x + i - 1 + j, y + h - 4 + j] = k[1]
    return w


def row(cells, rnd, x0, x1, y, kinds, colors, empty=0.12):
    """Товар стоит группами одинаковых, кое-где уже разобрали."""
    x = x0 + rnd.randint(0, 2)
    while x < x1 - 6:
        kind, base = rnd.choice(kinds), rnd.choice(colors)
        for _ in range(rnd.randint(2, 4)):
            trial = {}
            w = thing(trial, x, y, kind, base)
            if x + w > x1:
                return
            cells.update(trial)
            x += w + 1
        x += rnd.randint(8, 12) if rnd.random() < empty else rnd.randint(1, 2)


def board(cells, rnd, x0, x1, y, tags=True):
    """Полка: передняя кромка с ценниками и светлый верх, на котором стоит товар."""
    fill(cells, x0, x1, y, y + 2, STEEL_EDGE)
    fill(cells, x0, x1, y, y, "6f6e69")
    fill(cells, x0, x1, y + 3, y + 7, "84827b")
    x = x0 + rnd.randint(4, 9)
    while tags and x < x1 - 6:
        fill(cells, x, x + 4, y, y + 2, TAG)
        x += rnd.randint(11, 17)


SETS = {
    "grocery": ((("box", "bag"), ("b08a3e", "9a4a3e", "a59a86")), (("bag", "box"), ("a59a86", "7a8a5a", "b08a3e")), (("jar", "tin"), ("8a4a35", "5f7a45", "a8742e")), (("tin", "jar"), ("4d6a86", "9a4a3e", "4f7352")), (("box",), ("4d6a86", "a8742e", "7d4c62"))),
    "bread": ((("loaf",), ("9a6a35", "6b4426")), (("loaf",), ("a8783e", "9a6a35")), (("loaf",), ("6b4426", "a8783e")), (("pack", "box"), ("a8742e", "8a4a35", "a59a86")), (("box", "pack"), ("7d4c62", "b08a3e", "4d6a86"))),
    "canned": ((("tin",), ("5f7a45", "9a4a3e")), (("jar",), ("5f7a45", "a8742e", "8a4a35")), (("jar", "tin"), ("7d4c62", "b9b4a4", "5f7a45")), (("bag", "box"), ("b9b4a4", "7a8a5a")), (("tin",), ("a8742e", "4d6a86", "b9b4a4"))),
    "household": ((("big", "box"), ("4d6a86", "b9b4a4")), (("box",), ("4d6a86", "5f7a45", "b9b4a4")), (("pack",), ("a88a6a", "b9b4a4", "7a8a5a")), (("bottle", "pack"), ("b9b4a4", "4f7352", "7d4c62")), (("pack",), ("a5503f", "4d6a86"))),
    "drinks": ((("big",), ("5a7a86", "7a5a30")), (("bottle",), ("4f7352", "7a5a30", "6b3a35")), (("bottle",), ("6b3a35", "4f7352", "a59a86")), (("bottle", "jar"), ("a59a86", "7a5a30")), (("tin", "pack"), ("4d6a86", "9a4a3e", "4f7352"))),
}


def shelf(name):
    """Пристенный стеллаж 1,5 × 0,45 м, высотой 1,9 м, пять полок."""
    w, h, ground = 3 * CELL, 156, 151
    c, s, rnd = Canvas(w, h), Scene(w, h, ground), random.Random(name + "2")
    x0, x1, deep, tall = 1, 95, 29, 122
    cells = {}
    fill(cells, x0 + 4, x1 - 5, 8, tall - 4, DARK)
    for i, (kinds, colors) in enumerate(SETS[name]):
        y = 8 + i * 22
        fill(cells, x0 + 4, x1 - 5, y + 19, y + 21, "272624")
        board(cells, rnd, x0 + 4, x1 - 5, y)
        row(cells, rnd, x0 + 5, x1 - 5, y + 5, kinds, colors, 0.55 if name == "household" else 0.12)
    s.add(box(x0, x1, 0, tall, 0, deep), tones("7c7468"), 0, painted(cells))
    finish(c, s, f"shop_shelf_{name}", back=45, skirt=8)


def counter():
    """Прилавок 2 × 0,6 м, высотой 95 см: касса и весы."""
    w, h, ground = 4 * CELL, 122, 117
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 1, 127, 38, 61
    cells, wood = {}, [hexed(t) for t in tones("7d684c")]
    for i in range(3):
        a = x0 + 5 + i * 40
        fill(cells, a, a + 36, 10, 50, wood[1])
        fill(cells, a + 1, a + 35, 11, 49, wood[3])
        fill(cells, a + 1, a + 35, 49, 49, wood[5])
        fill(cells, a + 1, a + 1, 11, 48, wood[4])
    s.add(box(x0 + 2, x1 - 2, 0, 6, 3, deep), tones("3d3833"), -0.4)
    s.add(box(x0 + 1, x1 - 1, 6, 56, 1, deep), tones("7d684c"), 0, painted(cells))
    s.add(box(x0, x1, 56, tall, 0, deep), tones("9a9384"), 0.2)
    # Касса: повёрнута к продавцу, покупателю видна спинка с окошком суммы
    till = {}
    fill(till, 88, 104, 74, 79, "26302b")
    fill(till, 90, 91, 75, 78, "7fae7c")
    fill(till, 94, 95, 75, 78, "7fae7c")
    fill(till, 98, 99, 75, 78, "7fae7c")
    s.add(box(82, 112, tall, tall + 8, 8, 32), tones("5d5f61"), 0)
    s.add(box(85, 109, tall + 8, tall + 22, 10, 20), tones("74777a"), 0, painted(till))
    # Весы: корпус, стойка с табло и чаша
    show = {}
    fill(show, 29, 45, 87, 91, "26302b")
    fill(show, 32, 33, 88, 90, "b0523f")
    fill(show, 37, 38, 88, 90, "b0523f")
    s.add(box(24, 50, tall, tall + 6, 8, 28), tones("a6a7a2"), 0)
    s.add(box(22, 52, tall + 6, tall + 8, 6, 26), tones("9a9c98"), 0)
    s.add(box(36, 39, tall + 6, tall + 23, 27, 30), tones("7b7d7e"), 0)
    s.add(box(26, 49, tall + 23, tall + 33, 26, 31), tones("8a8c8c"), 0, painted(show))
    finish(c, s, None, back=60, skirt=8)
    # Тень от весов и кассы падает ровной полосой, без выступов в пиксель
    old = c.im.copy().load()
    for y in range(24, 48):
        for x in range(54, w - 1):
            if old[x, y] != old[x, y - 1] == old[x, y + 1] == old[x + 1, y] and sum(old[x, y][:3]) < sum(old[x + 1, y][:3]) and old[x - 1, y] in (old[x, y], old[x - 1, y - 1]):
                c.px[x, y] = old[x, y - 1]
    c.save("shop_counter")


def sausages(cells, x, y):
    """Палки колбасы штабелем торцом к нам."""
    for base, count in (("8a4436", 4), ("a86a55", 3)):
        for i in range(count):
            for up, step in ((0, 0), (7, 4)):
                if up and i == count - 1:
                    continue
                k = [hexed(t) for t in tones(base)]
                a, b = x + i * 8 + step, y + up
                fill(cells, a + 1, a + 5, b, b + 6, k[3])
                fill(cells, a, a + 6, b + 1, b + 5, k[3])
                fill(cells, a + 2, a + 4, b + 2, b + 4, k[5])
                fill(cells, a + 1, a + 5, b, b, k[1])
        x += count * 8 + 5
    return x


def cheese(cells, x, y):
    """Круглая головка сыра в жёлтой корке и рядом отрезанный клин с дырками."""
    for dy, (a, b) in enumerate(((2, 17), (1, 18), (0, 19), (0, 19), (0, 19), (0, 19), (0, 19), (1, 18), (2, 17))):
        fill(cells, x + a, x + b, y + dy, y + dy, "b8923f")
    fill(cells, x + 2, x + 17, y, y, "8c6a28")
    fill(cells, x + 2, x + 17, y + 8, y + 8, "d9b866")
    fill(cells, x + 1, x + 18, y + 7, y + 7, "cfae5e")
    for dy in range(9):
        fill(cells, x + 24, x + 36 - dy, y + dy, y + dy, "dcc67e")
    fill(cells, x + 24, x + 36, y, y, "9c7a34")
    fill(cells, x + 24, x + 24, y, y + 8, "b8923f")
    for a, b in ((27, 2), (31, 2), (27, 5)):
        fill(cells, x + a, x + a + 1, y + b, y + b + 1, "9c7a34")


def fish(cells, x, y, base):
    """Рыба на лотке со льдом: голова слева, раздвоенный хвост справа."""
    k = [hexed(t) for t in tones(base)]
    fill(cells, x - 1, x + 28, y, y + 1, "a9b4b6")
    body = ((5, 15), (3, 18), (1, 20), (0, 22), (1, 20), (3, 18), (6, 14))
    for dy, (a, b) in enumerate(body):
        fill(cells, x + a, x + b, y + 2 + dy, y + 2 + dy, k[(4, 4, 3, 3, 2, 2, 1)[dy]] if dy else k[5])
    for dy, (a, b) in enumerate(((25, 27), (24, 26), (23, 25), (22, 24), (23, 25), (24, 26), (25, 27))):
        fill(cells, x + a, x + b, y + 2 + dy, y + 2 + dy, k[2])
    # Жаберная крышка, плавник и глаз
    for dy in (1, 2, 3, 4, 5):
        cells[x + 6 + (dy == 3), y + 2 + dy] = k[0]
    fill(cells, x + 10, x + 13, y + 4, y + 4, k[1])
    fill(cells, x + 3, x + 4, y + 5, y + 5, "26302b")


def fridge(kind):
    """Холодильная витрина 2 × 0,8 м, высотой 1,25 м: колбаса с сыром, молочное или рыба."""
    w, h, ground = 4 * CELL, 132, 127
    c, s, rnd = Canvas(w, h), Scene(w, h, ground), random.Random("fridge" + kind)
    x0, x1, deep, tall = 1, 127, 51, 80
    cells, white = {}, [hexed(t) for t in tones(ENAMEL)]
    fill(cells, x0 + 1, x1 - 2, 8, 9, white[1])
    fill(cells, x0 + 1, x1 - 2, 30, 31, "4d6a86")
    for i in range(3):
        fill(cells, x0 + 78, x0 + 112, 13 + i * 5, 14 + i * 5, white[0])
        fill(cells, x0 + 78, x0 + 112, 12 + i * 5, 12 + i * 5, white[5])
    left, right = x0 + 6, x1 - 7
    fill(cells, left - 2, right + 2, 34, 77, "6d706f")
    fill(cells, left, right, 36, 75, GLASS)
    for y in (36, 56):
        fill(cells, left, right, y, y + 6, "6f7776")
        fill(cells, left, right, y, y + 1, "9aa09d")
        x = left + 5
        while x < right - 8:
            fill(cells, x, x + 5, y, y + 2, TAG)
            x += rnd.randint(15, 20)
    if kind == "sausage":
        x = sausages(cells, left + 4, 40)
        cheese(cells, x + 2, 40)
        row(cells, rnd, left + 3, left + 60, 60, ("pack",), ("b9b4a4", "4d6a86", "a8742e"), 0)
        row(cells, rnd, left + 66, right, 60, ("tin", "pack"), ("b9b4a4", "7d4c62", "5f7a45"), 0)
    elif kind == "milk":
        row(cells, rnd, left + 2, right, 40, ("bottle", "box"), ("b9b4a4", "8fa3ad"), 0.2)
        row(cells, rnd, left + 2, right, 60, ("tin", "pack"), ("b9b4a4", "4d6a86", "8fa3ad", "a5503f"), 0.2)
    else:
        for i, base in enumerate(("7f8d92", "7f8d92", "a77a63")):
            fish(cells, left + 6 + i * 31, 40, base)
        row(cells, rnd, left + 2, left + 78, 60, ("pack", "bag"), ("4d6a86", "a5503f", "b9b4a4"), 0.9)
    shine = {"sausage": 0, "milk": 27, "fish": 48}[kind]
    for (x, y), tone in list(cells.items()):
        # Широкий блик наискось поверх товара
        if 36 <= y <= 75 and left <= x <= right and (x - (75 - y) * -1 - left - shine) % 70 in (*range(30, 36), 39, 40):
            cells[x, y] = "".join(f"{round(int(tone[i:i + 2], 16) * 0.74 + v * 0.26):02x}" for i, v in ((0, 0x7f), (2, 0x90), (4, 0x92)))
    s.add(box(x0 + 2, x1 - 2, 0, 6, 3, deep), tones("3d3f40"), -0.4)
    s.add(box(x0, x1, 6, tall, 0, deep), tones(ENAMEL), 0, painted(cells))
    finish(c, s, f"shop_fridge_{kind}", back=70, skirt=8)


def cooler():
    """Холодильник с напитками 0,9 × 0,6 м, высотой 2 м, со стеклянной дверью."""
    w, h, ground = 2 * CELL, 166, 161
    c, s, rnd = Canvas(w, h), Scene(w, h, ground), random.Random("cooler5")
    x0, x1, deep, tall = 3, 61, 37, 128
    cells = {}
    paint = [hexed(t) for t in tones("3f5f7f")]
    letters, wide = text_mask("НАПИТКИ", 1)
    fill(cells, x0 + 1, x1 - 2, tall - 14, tall - 3, "8f3f35")
    fill(cells, x0 + 1, x1 - 2, tall - 14, tall - 14, paint[0])
    for a, b in letters:
        cells[(x0 + x1 - wide) // 2 + a, tall - 5 - b] = "d2c9b0"
    left, right = x0 + 6, x1 - 7
    fill(cells, left - 3, right + 3, 13, tall - 17, "8d9090")
    fill(cells, left - 3, right + 3, 13, 13, "55585a")
    fill(cells, left, right, 16, tall - 20, GLASS)
    for i, base in enumerate((("5a7a86", "7a5a30"), ("8f3f35", "4f7352"), ("a8742e", "8f3f35"), ("4f7352", "b9b4a4"))):
        y = 16 + i * 23
        fill(cells, left, right, y, y + 4, "6f7776")
        fill(cells, left, right, y, y, "9aa09d")
        row(cells, rnd, left + 1, right + 1, y + 3, ("big" if i == 0 else "bottle",), base, 0.3)
    for (x, y), tone in list(cells.items()):
        if 16 <= y <= tall - 20 and left <= x <= right and (x + y - left) % 74 in (*range(48, 53), 56, 57):
            cells[x, y] = "".join(f"{round(int(tone[i:i + 2], 16) * 0.74 + v * 0.26):02x}" for i, v in ((0, 0x7f), (2, 0x90), (4, 0x92)))
    fill(cells, right + 1, right + 2, 56, 76, "c3c5c3")
    fill(cells, right + 1, right + 2, 55, 55, "55585a")
    for i in range(2):
        fill(cells, x0 + 8, x1 - 9, 5 + i * 3, 5 + i * 3, paint[0])
    s.add(box(x0, x1, 0, tall, 0, deep), tones("3f5f7f"), 0, painted(cells))
    finish(c, s, "shop_cooler", back=55, skirt=8)


def door():
    """Входная дверь: крашеный металл, сверху стекло с графиком работы. Стоит в проёме, верха не видно."""
    k = tones("5c6b62")
    c = Canvas(2 * CELL, 4 * CELL)
    c.rect(0, 0, 63, 127, k[0])
    c.rect(1, 1, 62, 127, k[2])
    c.rect(1, 1, 62, 1, k[4])
    c.framed(4, 4, 59, 124, k[3], k[0])
    c.rect(5, 5, 58, 5, k[5])
    c.rect(5, 6, 5, 123, k[4])
    c.rect(58, 6, 58, 123, k[2])
    c.framed(11, 14, 52, 71, GLASS, k[0])
    c.rect(11, 72, 52, 72, k[5])
    for y in range(15, 71):
        for x in range(12, 52):
            if (x + y - 24) % 90 in (*range(46, 53), 57, 58):
                c.dot(x, y, "434c4e")
    # График работы изнутри на стекле
    c.framed(16, 40, 31, 60, "c2bba6", "8c8672")
    c.rect(19, 43, 28, 44, "8f3f35")
    for y in (47, 50, 53, 56):
        c.rect(19, y, 28 if y != 53 else 25, y, "6d685a")
    c.framed(11, 82, 52, 115, k[3], k[1])
    c.rect(12, 114, 51, 114, k[5])
    c.framed(53, 72, 57, 90, "a3a5a6", "3a3c3e")
    c.rect(54, 73, 54, 89, "c3c5c3")
    c.rect(0, 126, 63, 127, k[0])
    fit_opening(c, "shop_door")


def sign(name="shop_sign", text="ПРОДУКТЫ", base="4d6b58"):
    """Вывеска, короб толщиной 12 см, поэтому сверху видна полоса в 7 px."""
    letters, wide = text_mask(text, 2)
    w, h = max(152, (wide + 25) // 2 * 2), 35
    c, k = Canvas(w, h), tones(base)
    c.framed(0, 0, w - 1, 31, k[3], k[0])
    c.rect(1, 1, w - 2, 7, k[5])
    c.rect(1, 8, w - 2, 8, k[4])
    c.rect(1, 29, w - 2, 30, k[2])
    c.has_top = True
    for a, b in letters:
        c.dot((w - wide) // 2 + a, 12 + b, "d8d0b8")
    c.rect(2, 32, w - 1, h - 1, draw.SHADOW)
    c.save(name)


def band(name, base):
    """Цветной фриз, на котором висит вывеска: кассеты по 2 м. Выступ 6 см, в игре повторяется вдоль всего магазина."""
    w, h = 128, 35
    c, k = Canvas(w, h), tones(base)
    # Короб вывески выступает над фризом и под ним на два пикселя
    c.framed(0, 2, w - 1, 29, k[2], k[0])
    c.rect(1, 3, w - 2, 5, k[4])
    c.rect(1, 27, w - 2, 28, k[1])
    c.rect(w // 2 - 14, 6, w // 2 - 14, 26, k[1])
    c.rect(w // 2 - 13, 6, w // 2 - 13, 26, k[3])
    c.has_top = True
    c.rect(0, 30, w - 1, 31, draw.SHADOW)
    c.save(name)


def roof_sign():
    """Большая вывеска супермаркета: короб 10 на 1,6 м стоит на краю крыши, толщина 20 см, верх 11 px."""
    letters, wide = text_mask("СУПЕРМАРКЕТ", 8)
    letters |= {(a + i, b) for a, b in letters for i in (1, 2)}
    top, face, foot = top_px(20), 102, 9
    w, h = (wide + 101) // 2 * 2, top + face + foot
    c, k = Canvas(w + 6, h), tones("9a3a34")
    # Стойки, на которых короб закреплён за бортом крыши
    for x in range(28, w - 26, (w - 62) // 6):
        c.framed(x, h - foot - 1, x + 5, h - 1, "6b6d6c", "363838")
    c.framed(0, 0, w - 1, top + face - 1, k[3], k[0])
    c.rect(1, 1, w - 2, top - 2, k[5])
    c.rect(1, top - 1, w - 2, top - 1, k[4])
    c.rect(1, top + face - 4, w - 2, top + face - 2, k[2])
    # Стыки листов на верхней грани и на лице
    for x in (w // 3, 2 * w // 3):
        c.rect(x, 1, x, top - 2, k[4])
    c.has_top = True
    rows = 1 + max(b for _, b in letters)
    left, low = (w - wide) // 2, top + (face - rows) // 2 - 1
    for a, b in letters:
        c.dot(left + a, low + b, "ddd5be" if (a, b + 1) in letters else "b9b09a")
    # Тень короба на крыше справа
    c.rect(w, top + 6, w + 5, h - 1, draw.SHADOW)
    c.save("supermarket_roof_sign")


def glazing(name):
    """Витрина 3 на 1,4 м: алюминиевая рама, четыре стекла, за ними полки с товаром, сверху красный козырёк в 12 см."""
    w, h, rnd = 192, 104, random.Random(name)
    hood, low = 20, 97
    c, k, frame = Canvas(w, h), tones("9a3a34"), tones("a9a69d")
    c.framed(0, 0, w - 1, hood, k[3], k[0])
    c.rect(1, 1, w - 2, top_px(12), k[5])
    c.rect(1, top_px(12) + 1, w - 2, top_px(12) + 1, k[4])
    c.rect(1, hood - 2, w - 2, hood - 1, k[2])
    c.framed(2, hood + 1, w - 3, low, frame[3], "4b4a47")
    pane = (w - 4 - 5 * 4) // 4
    for i in range(4):
        x0, x1, y0, y1 = 6 + i * (pane + 4), 6 + i * (pane + 4) + pane - 1, hood + 5, low - 4
        cells = {(x, y): GLASS for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)}
        for y in range(y1, y0 + 16, -21):
            x = x0 + 2 + rnd.randint(0, 5)
            while x < x1 - 7:
                size, up, color = rnd.choice((5, 6, 8)), rnd.choice((9, 11, 13)), rnd.choice(GOODS)
                for gx in range(x, x + size):
                    for gy in range(y - up, y):
                        is_label = size > 5 and x < gx < x + size - 1 and gy in (y - up // 2, y - up // 2 - 1)
                        cells[(gx, gy)] = "c4bba6" if is_label else color
                x += size + rnd.choice((2, 2, 3, 9))
            for x in range(x0, x1 + 1):
                cells[(x, y)] = "8c8779"
        spots = list(cells)
        out = np.array([cells[s] for s in spots], dtype=object)
        shine(out, np.full(len(spots), True), np.array([x - x0 - (y1 - y) + 12 + i % 2 * 14 for x, y in spots]))
        for (x, y), color in zip(spots, out):
            c.dot(x, y, color)
        # Тень козырька на стекле
        c.rect(x0, y0, x1, y0 + 2, "1d2324")
        c.rect(x0 - 1, y0 - 1, x0 - 1, y1 + 1, frame[1])
    c.rect(3, hood + 2, w - 4, hood + 3, frame[1])
    # Отлив под рамой
    c.framed(0, low - 1, w - 1, low + 3, frame[4], "4b4a47")
    c.rect(1, low + 2, w - 2, low + 2, frame[2])
    c.rect(2, low + 4, w - 1, h - 1, draw.SHADOW)
    c.has_top = True
    c.save(name)


def entrance_canopy():
    """Козырёк над двойными дверями: 2,3 м, вынос 60 см, поэтому сверху видно 34 px."""
    w, top, face = 144, top_px(60), 10
    c, k = Canvas(w, top + face + 4), tones("9a3a34")
    c.framed(0, 0, w - 1, top + face - 1, k[3], k[0])
    c.rect(1, 1, w - 2, top - 1, k[4])
    # Фальцы кровельного листа и светлая кромка
    for x in range(24, w - 8, 24):
        c.rect(x, 2, x, top - 3, k[3])
        c.rect(x + 1, 2, x + 1, top - 3, k[5])
    c.rect(1, top - 2, w - 2, top - 1, k[5])
    c.rect(1, top + face - 3, w - 2, top + face - 2, k[2])
    c.rect(3, top + face, w - 1, top + face + 3, draw.SHADOW)
    c.has_top = True
    c.save("supermarket_canopy")


def supermarket():
    roof_sign()
    entrance_canopy()
    for i in range(3):
        glazing(f"supermarket_window_{i}")


def signs():
    sign()
    band("shop_band", "4d6b58")
    # Внутри у всех одни и те же полки с едой и бытовым, поэтому аптек и парикмахерских нет
    for name, text, base in (("market", "МИНИМАРКЕТ", "8a4238"), ("shop", "МАГАЗИН", "3f5f86"), ("bakery", "ПЕКАРНЯ", "8a6238"), ("household", "ХОЗТОВАРЫ", "4f6672"), ("grocery", "ПРОДУКТЫ 24", "7d3f4c")):
        sign("shop_sign_" + name, text, base)
        band("shop_band_" + name, base)


if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    everything = {"shelves": lambda: [shelf(n) for n in SETS], "counter": counter, "fridge": lambda: [fridge(k) for k in ("sausage", "milk", "fish")], "cooler": cooler, "door": door, "sign": signs, "supermarket": supermarket}
    for key in sys.argv[1:] or everything:
        everything[key]()

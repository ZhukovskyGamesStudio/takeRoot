"""Гаражи и трансформаторная будка: ворота, железная дверь, бетонный пол. Запуск из корня: python Tools/ArtGeneration/garages.py

Ворота стоят в проёме, как и все двери, поэтому видна только их передняя сторона."""
import os
import random
import numpy as np
import draw
from courtyard import finish, tones
from draw import Canvas
from solids import Scene, box
from street import RUST, hexed, rust_strips, rusted
from yard import CELL

OUT = "Assets/Sprites/Generated/Street"
FLOORS = "Assets/Sprites/Generated/HouseFloors"
HEIGHT = 4 * CELL
GATES = {"green": "56684f", "brown": "6e4a3c", "grey": "7b7d7a", "blue": "4d6474"}
FLAT = "ворота в проёме стены, как готовая дверь"


def fit_opening(c, name):
    """Перемычка начинается на пиксель выше полотна: рама заходит под неё, иначе в щель видно комнату."""
    full = Canvas(c.im.width, c.im.height + 1)
    full.im.paste(c.im, (0, 1))
    full.im.paste(c.im.crop((0, 0, c.im.width, 1)), (0, 0))
    full.save(name, flat=FLAT)


def leaf(c, x0, x1, y0, y1, k):
    """Створка: лист с отогнутой кромкой."""
    c.framed(x0, y0, x1, y1, k[3], k[0])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, k[5])
    c.rect(x0 + 1, y0 + 2, x0 + 1, y1 - 1, k[4])
    c.rect(x1 - 1, y0 + 2, x1 - 1, y1 - 1, k[2])
    c.rect(x0 + 1, y1 - 2, x1 - 1, y1 - 1, k[2])


def between(a, b):
    return "".join(f"{(int(a[i:i + 2], 16) + int(b[i:i + 2], 16)) // 2:02x}" for i in (0, 2, 4))


def rust_along(c, rnd, x0, x1, bottom, count, paint):
    """Ржавчина низкой полосой у нижней кромки, концы сходят на нет."""
    heights = rust_strips(rnd, x1 - x0, count)
    for i, high in enumerate(int(v) for v in heights):
        if high:
            c.rect(x0 + i, bottom - high + 1, x0 + i, bottom, RUST)
            if high > 1:
                c.dot(x0 + i, bottom - high + 1, between(RUST, paint))


def hinge(c, x, y, k):
    c.framed(x, y, x + 4, y + 9, k[2], k[0])
    c.rect(x + 1, y + 1, x + 3, y + 2, k[5])


def gate(name, base, width):
    """Двустворчатые гаражные ворота 2,5 м: на створках по два поперечных уголка, посередине засов с замком."""
    rnd, k = random.Random(name), tones(base)
    w = width * CELL
    c = Canvas(w, HEIGHT)
    c.rect(0, 0, w - 1, HEIGHT - 1, k[0])
    c.rect(1, 1, w - 2, HEIGHT - 1, k[2])
    c.rect(1, 1, w - 2, 1, k[4])
    middle = w // 2
    for x0, x1 in ((5, middle - 1), (middle, w - 6)):
        leaf(c, x0, x1, 5, HEIGHT - 3, k)
        for y in (34, 88):
            # Уголок поперёк створки: сверху светлая полка
            c.rect(x0 + 2, y, x1 - 2, y + 1, k[5])
            c.rect(x0 + 2, y + 2, x1 - 2, y + 5, k[3])
            c.rect(x0 + 2, y + 6, x1 - 2, y + 6, k[1])
        # Вентиляция наверху
        a = (x0 + x1) // 2
        for i in range(3):
            c.rect(a - 9, 13 + i * 5, a + 9, 14 + i * 5, k[0])
            c.rect(a - 9, 15 + i * 5, a + 9, 15 + i * 5, k[4])
    for y in (24, 98):
        hinge(c, 3, y, k)
        hinge(c, w - 8, y, k)
    # Проушины и навесной замок
    c.framed(middle - 9, 60, middle + 8, 66, "66686b", "2a2a2d")
    c.rect(middle - 8, 61, middle + 7, 61, "85878a")
    c.framed(middle - 4, 66, middle + 3, 75, "8f7a45", "2f2718")
    c.rect(middle - 3, 67, middle + 2, 67, "b39c62")
    c.rect(middle - 1, 70, middle, 72, "2f2718")
    rust_along(c, rnd, 6, w - 7, HEIGHT - 3, 3, base)
    c.rect(0, HEIGHT - 2, w - 1, HEIGHT - 1, k[0])
    fit_opening(c, name)


def transformer_door():
    """Железная дверь будки 1 м: жалюзи внизу, жёлтый знак с молнией."""
    k = tones("70747a")
    c = Canvas(2 * CELL, HEIGHT)
    c.rect(0, 0, 63, HEIGHT - 1, k[0])
    c.rect(1, 1, 62, HEIGHT - 1, k[2])
    leaf(c, 4, 59, 4, HEIGHT - 3, k)
    for y in (18, 98):
        hinge(c, 2, y, k)
    for i in range(7):
        y = 80 + i * 5
        c.rect(14, y, 49, y + 1, k[0])
        c.rect(14, y + 2, 49, y + 2, k[5])
    # Треугольник 25 см с молнией
    top, half = 24, 13
    for i in range(23):
        reach = round((i + 1) * half / 23)
        for x in range(32 - reach, 31 + reach + 1):
            is_edge = i > 20 or x < 32 - reach + 2 or x > 31 + reach - 2
            c.dot(x, top + i, "26241d" if is_edge else "c0a03c")
    c.path([(32, top + 8), (30, top + 13)], "26241d")
    c.path([(33, top + 8), (31, top + 13)], "26241d")
    c.path([(30, top + 13), (33, top + 13)], "26241d")
    c.path([(33, top + 13), (31, top + 18)], "26241d")
    # Ручка и личинка
    c.framed(50, 60, 54, 70, "8c8f92", "2a2c30")
    c.rect(51, 61, 53, 61, "b4b7b9")
    rust_along(c, random.Random(4), 5, 59, HEIGHT - 3, 1, "70747a")
    c.rect(0, HEIGHT - 2, 63, HEIGHT - 1, k[0])
    fit_opening(c, "transformer_door")


def transformer_cabinet():
    """Железный шкаф подстанции 1,5 × 0,9 м, высотой 2 м: две дверцы, на левой приборы, на правой знак."""
    w, h, ground = 3 * CELL, 179, 173
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 2, 93, 57, 122
    paint, rnd = tones("78806f"), random.Random("cabinet")
    middle = (x0 + x1) // 2
    heights = rust_strips(rnd, x1 - x0, 1)

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        for left, right in ((x0 + 5, middle - 2), (middle + 2, x1 - 6)):
            leaf_at = face & (a >= left) & (a <= right) & (b >= 12) & (b <= tall - 7)
            inside = face & (a > left) & (a < right) & (b > 12) & (b < tall - 7)
            out[leaf_at] = hexed(paint[0])
            out[inside] = hexed(paint[3])
            out[inside & (b == tall - 8)] = hexed(paint[5])
            out[inside & (a == left + 1)] = hexed(paint[4])
            for i in range(4):
                out[inside & (a > left + 6) & (a < right - 6) & (b == 22 + i * 5)] = hexed(paint[0])
                out[inside & (a > left + 6) & (a < right - 6) & (b == 21 + i * 5)] = hexed(paint[5])
        for left in (x0 + 11, x0 + 26):
            # Круглые вертикальные приборы остаются круглыми
            r = np.hypot(x - left - 6, y - 94)
            out[face & (r < 7)] = "26282a"
            out[face & (r < 5.6)] = "c4bfae"
            out[face & (r < 5) & (np.abs((x - left - 6) - (y - 94) * 0.6) < 0.8) & (y > 93)] = "7a2f28"
        for left, tone in ((x0 + 14, "8a3a30"), (x0 + 23, "4f6b45"), (x0 + 32, "26282a")):
            out[face & (a >= left) & (a < left + 5) & (b >= 74) & (b < 79)] = "26282a"
            out[face & (a > left) & (a < left + 4) & (b > 74) & (b < 78)] = tone
        cx, foot = (middle + 2 + x1 - 6) // 2, 82
        for i in range(20):
            reach = round((20 - i) * 11 / 20)
            line = face & (b == foot + i) & (np.abs(a - cx) <= reach)
            out[line] = "26241d"
            if 1 < i < 18:
                out[line & (np.abs(a - cx) < reach - 1)] = "c0a03c"
        for i in range(10):
            # Молния: два косых штриха, соединённых полкой
            k = cx + 1 - i // 2 if i < 5 else cx + 1 - (i - 5) // 2
            out[face & (b == foot + 13 - i) & ((a == k) | (i == 4) & (np.abs(a - cx) < 2))] = "26241d"
        out[face & (np.abs(a - middle - 6) <= 1) & (b >= 58) & (b <= 68)] = "a3a5a6"
        out[face & (np.abs(a - middle + 6) <= 1) & (b >= 58) & (b <= 68)] = "a3a5a6"
        rusted(out, face, x - x0, y - 5, heights, between(RUST, "78806f"))
        return np.zeros(x.shape), list(out)
    s.add(box(x0 + 3, x1 - 3, 0, 5, 3, deep - 3), tones("4b4844"), -0.6)
    s.add(box(x0, x1, 5, tall, 0, deep), paint, 0, front)
    finish(c, s, "transformer_cabinet", back=70, skirt=10)


def concrete_floor():
    """Стяжка: пыльный бетон с редкими камешками, повтор через четыре клетки."""
    size, rnd = 4 * CELL, random.Random("concrete")
    c = Canvas(size, size)
    c.rect(0, 0, size - 1, size - 1, "77746e")

    for _ in range(46):
        x, y, tone = rnd.randrange(size), rnd.randrange(size), rnd.choice(("6a6761", "858279"))
        for i in range(rnd.randint(1, 3)):
            c.dot((x + i) % size, y, tone)
    for row in range(4):
        for column in range(4):
            # Слева направо, снизу вверх
            part = c.im.crop((column * CELL, size - (row + 1) * CELL, (column + 1) * CELL, size - row * CELL)).convert("RGB")
            part.save(f"{FLOORS}/concrete_{row * 4 + column}.png")
    return c.im


if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for gate_name, tone in GATES.items():
        gate(f"gate_{gate_name}", tone, 5)
    transformer_door()
    transformer_cabinet()
    concrete_floor()

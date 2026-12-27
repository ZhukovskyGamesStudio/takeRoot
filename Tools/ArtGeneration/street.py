"""Мелкие постройки у улиц: остановка, ларёк, гаражи, трансформаторная будка. Запуск из корня: python Tools/ArtGeneration/street.py [что рисовать]

Размеры в пикселях, 1 px = 1,56 см. Всё собирается из тел, см. solids.py."""
import random
import sys
import numpy as np
import draw
from courtyard import drum, finish, picker, tones
from draw import Canvas
from solids import DEPTH, Scene, box
from yard import CELL, IRON_TONES, WOOD_TONES, shade

OUT = "Assets/Sprites/Generated/Street"
SHELTER = tones("4f6b7c")
RUST, RUST_EDGE = "6b4a3a", "6a5f5c"
CONCRETE = tones("8a867e")
SIGN_BLUE, SIGN_WHITE, SIGN_DARK = "2f5a86", "c9c8c2", "23272b"


def hexed(tone):
    """Цвет из палитры строкой: кортеж по маске не присвоить."""
    return tone if isinstance(tone, str) else "".join(f"{v:02x}" for v in tone[:3])


def ribbed(step, along="x", start=0):
    """Профлист: на каждой волне тёмный жёлоб и светлый гребень."""
    def mark(x, h, d, n):
        k = np.mod(np.floor(x if along == "x" else d) - start, step)
        return np.where(k == 0, -0.9, np.where(k == 1, 0.7, 0))
    return mark


# ---------- Остановка ----------

STOP_W, STOP_H, STOP_DEPTH = 184, 148, 84


def bus_sign(s, x, d):
    """Знак остановки на столбе: синий щиток, в белом окне автобус."""
    s.add(box(x - 1.5, x + 1.5, 0, 172, d, d + 3), IRON_TONES, 0.6)
    left, low = x - 11, 140

    def rule(px, h, q, n):
        a, b = np.floor(px - left), np.floor(h - low)
        front = n[2] < -0.6
        bus = (a >= 6) & (a <= 15) & (b >= 9) & (b <= 21)
        return [(front, SIGN_BLUE), (front & (a >= 4) & (a <= 17) & (b >= 6) & (b <= 24), SIGN_WHITE), (front & bus, SIGN_DARK),
                (front & (a >= 7) & (a <= 14) & (b >= 15) & (b <= 19), SIGN_WHITE), (front & (b == 11) & ((a == 7) | (a == 14)), SIGN_WHITE),
                (front & (b == 8) & ((a == 7) | (a == 8) | (a == 13) | (a == 14)), SIGN_DARK)]
    s.add(box(left, left + 22, low, low + 31, d - 2, d), tones(SIGN_BLUE), 0, picker(rule))


def rust_strips(rnd, length, count, wide=(14, 30)):
    """Ржавчина низкой полосой у нижней кромки: концы сходят на нет, в одном месте чуть выше. Высота по столбцам."""
    heights = np.zeros(length + 1)
    for i in range(count):
        part, size = length // count, rnd.randint(*wide)
        start, peak = part * i + rnd.randint(4, max(5, part - size - 4)), rnd.randint(5, size - 7)
        for k in range(size):
            edge = min(k, size - 1 - k)
            heights[min(length, start + k)] = 1 if edge < 3 else 3 if peak <= k < peak + 3 else 2
    return heights


def rusted(out, on, along, up, heights, edge=RUST_EDGE):
    """Верхний ряд полосы — между ржавчиной и краской."""
    top = heights[np.clip(np.floor(along).astype(int), 0, len(heights) - 1)]
    level = np.floor(up)
    out[on & (top > 0) & (level < top)] = RUST
    out[on & (top > 1) & (level == top - 1)] = edge


def roof_mark(x0, seed, along="x"):
    """Профлист крыши, ржавчина только на переднем торце."""
    size = STOP_W if along == "x" else STOP_DEPTH
    heights = rust_strips(random.Random(seed), size, 2 if along == "x" else 1)

    def mark(x, y, d, n):
        out, top, face = np.full(x.shape, None, object), n[1] > 0.6, n[2] < -0.6
        # Поперечные рёбра по строкам рисунка, иначе часть теряется
        waves = ribbed(12, start=x0)(x, y, d, n) if along == "x" else np.where(np.mod(np.floor(d * DEPTH), 10) == 4, 0.7, 0)
        rusted(out, face, x - x0, y - STOP_H + 5, heights)
        return np.where(top, waves, 0), list(out)
    return mark


def bin_at(s, x, d):
    """Урна: крашеное ведро на ножке."""
    s.add(drum(x, d, 8, 4, 32, 9.5), tones("5b5f58"), 0.2)
    s.add(drum(x, d, 7, 31.5, 33), tones("33352f"), -1.4, seam=False)


def bench(s, x0, x1, d0, along="x"):
    """Скамья: доски на железных стойках."""
    if along == "x":
        for x in (x0 + 10, x1 - 14):
            s.add(box(x, x + 4, 4, 28, d0 + 4, d0 + 20), IRON_TONES, 0)
        for d in (d0, d0 + 11):
            s.add(box(x0, x1, 28, 31, d, d + 9 + 2 * (d == d0)), WOOD_TONES, 0.8)
        return
    for d in (d0 + 10, d0 + STOP_W - 42):
        s.add(box(x0 + 4, x0 + 18, 4, 28, d, d + 4), IRON_TONES, 0)
    for x in (x0, x0 + 11):
        s.add(box(x, x + 9, 28, 31, d0, d0 + STOP_W - 28), WOOD_TONES, 0.8)


def stop_front():
    """Павильон, открытый к нам: стены из профлиста, крыша с наклоном назад, скамья."""
    w, h, ground = 7 * CELL, 232, 226
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep = 8, 8 + STOP_W, STOP_DEPTH
    s.add(box(x0 - 4, x1 + 4, 0, 4, -4, deep + 2), CONCRETE, 0.2)
    s.add(box(x0 + 2, x1 - 2, 4, STOP_H - 8, deep - 4, deep), SHELTER, -0.3, ribbed(9, start=x0 + 3))
    for x in (x0, x1 - 4):
        for d in (2, deep - 6):
            s.add(box(x, x + 4, 4, STOP_H - 6, d, d + 4), SHELTER, -0.6, seam=False)
        s.add(box(x + 1, x + 3, 12, STOP_H - 8, 6, deep - 6), SHELTER, 0, ribbed(9, "d"), seam=False)
    bench(s, x0 + 14, x1 - 40, deep - 34)
    bin_at(s, x1 - 22, deep - 26)
    s.add(box(x0 - 5, x1 + 5, STOP_H - 6, STOP_H, -8, deep + 4), SHELTER, 0.3, roof_mark(x0, 3))
    bus_sign(s, w - 13, 6)
    finish(c, s, "bus_stop", back=100, skirt=14)


def stop_back():
    """Тот же павильон спиной: дорога за ним."""
    w, h, ground = 7 * CELL, 258, 252
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep = 8, 8 + STOP_W, STOP_DEPTH
    s.add(box(x0 - 4, x1 + 4, 0, 4, 0, deep + 4), CONCRETE, 0.2)
    rnd = random.Random(8)
    heights = rust_strips(rnd, STOP_W, 3)
    # Объявления: выцветшие листы, у одного снизу отрывные полоски
    ads = ((44, 78, 20, 26, "b9b3a0"), (70, 86, 15, 20, "c4bfb0"), (132, 74, 18, 24, "b8a878"))
    waves = ribbed(9, start=x0 + 3)

    def wall(x, y, d, n):
        front, paint = n[2] < -0.6, np.full(x.shape, None, object)
        rusted(paint, front, x - x0, y - 5, heights)
        for a, b, wide, tall, k in ads:
            on = front & (x > a) & (x < a + wide) & (y > b) & (y < b + tall)
            paint[on] = k
            paint[on & (np.mod(np.floor(y - b), 4) == 2) & (x > a + 3) & (x < a + wide - 3) & (y > b + 7) & (y < b + tall - 4)] = "77716a"
            paint[on & (y < b + 5) & (np.mod(np.floor(x - a), 4) == 2)] = "77716a"
        return waves(x, y, d, n), list(paint)
    s.add(box(x0, x1, 4, STOP_H - 8, 0, 4), SHELTER, 0, wall)
    s.add(box(x0 - 5, x1 + 5, STOP_H - 6, STOP_H, -4, deep + 8), SHELTER, 0.3, roof_mark(x0, 4))
    bus_sign(s, w - 13, deep - 4)
    finish(c, s, "bus_stop_back", back=110, skirt=14)


def stop_side():
    """Павильон у улицы, идущей вглубь: спина слева, открыт вправо. Торцы закрыты до пояса, выше проём."""
    w, h, ground = 4 * CELL, 324, 318
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep = 6, 6 + STOP_DEPTH, STOP_W
    s.add(box(x0 - 2, x1 + 4, 0, 4, -4, deep + 4), CONCRETE, 0.2)
    s.add(box(x0, x0 + 4, 4, STOP_H - 8, 2, deep - 2), SHELTER, -0.4, ribbed(9, "d"))
    for d in (0, deep - 4):
        for x in (x0, x1 - 4):
            s.add(box(x, x + 4, 4, STOP_H - 6, d, d + 4), SHELTER, 0, seam=False)
        s.add(box(x0 + 4, x1 - 4, 8, 62, d + 1, d + 3), SHELTER, 0, ribbed(9, start=x0 + 3), seam=False)
        s.add(box(x0 + 4, x1 - 4, 62, 66, d, d + 4), SHELTER, 0.4, seam=False)
    bench(s, x0 + 10, 0, 14, "d")
    s.add(box(x0 - 4, x1 + 8, STOP_H - 6, STOP_H, -5, deep + 5), SHELTER, 0.3, roof_mark(x0, 5, "d"))
    bus_sign(s, w - 13, 8)
    finish(c, s, "bus_stop_side", back=200, skirt=14)


# ---------- Ларёк ----------

LETTERS = {"К": "10001 10010 10100 11000 10100 10010 10001", "И": "10001 10001 10011 10101 11001 10001 10001", "О": "01110 10001 10001 10001 10001 10001 01110", "С": "01110 10001 10000 10000 10000 10001 01110",
           "П": "11111 10001 10001 10001 10001 10001 10001", "Р": "11110 10001 10001 11110 10000 10000 10000", "Д": "00110 01010 01010 01010 01010 11111 10001", "У": "10001 10001 10001 01111 00001 10001 01110",
           "Т": "11111 00100 00100 00100 00100 00100 00100", "Ы": "100001 100001 100001 111001 100101 100101 111001", "Х": "10001 10001 01010 00100 01010 10001 10001", "Л": "00111 01001 01001 01001 01001 01001 10001",
           "Е": "11111 10000 10000 11110 10000 10000 11111", "Б": "11111 10000 10000 11110 10001 10001 11110",
           "Н": "10001 10001 10001 11111 10001 10001 10001", "А": "01110 10001 10001 11111 10001 10001 10001",
           "Ш": "10101 10101 10101 10101 10101 10101 11111", "Й": "10101 10001 10011 10101 11001 10001 10001", " ": "000 000 000 000 000 000 000",
           "М": "10001 11011 10101 10101 10001 10001 10001", "Г": "11111 10000 10000 10000 10000 10000 10000", "З": "01110 10001 00001 00110 00001 10001 01110",
           "Я": "01111 10001 10001 01111 00101 01001 10001", "В": "11110 10001 10001 11110 10001 10001 11110", "2": "01110 10001 00001 00110 01000 10000 11111",
           "4": "00010 00110 01010 10010 11111 00010 00010"}


def text_mask(text, scale):
    """Надпись клеточками scale×scale: словарь занятых (x, y) и ширина."""
    cells, x = set(), 0
    for letter in text:
        rows = LETTERS[letter].split()
        cells |= {(x + i, j) for j, r in enumerate(rows) for i, k in enumerate(r) if k == "1"}
        x += len(rows[0]) + 1
    return {(a * scale + i, b * scale + j) for a, b in cells for i in range(scale) for j in range(scale)}, (x - 1) * scale


GOODS = "9a4a3e", "b08a3e", "4f7352", "4d6a86", "a59a86", "7d4c62", "6d5136"


def shine(out, on, across):
    """Блик под 45°: широкая полоса, просвет и узкая. Товар сквозь него виден."""
    for i in np.where(on & ((across >= 0) & (across < 5) | (across >= 7) & (across < 9)))[0]:
        below, light = (int(str(out[i])[k:k + 2], 16) for k in (0, 2, 4)), (0x7f, 0x90, 0x92)
        out[i] = "".join(f"{round(v * 0.72 + w * 0.28):02x}" for v, w in zip(below, light))


def kiosk(name, base, text, is_open):
    """Ларёк 3 × 2,2 м: витрина с товаром, окошко продавца с полкой, вывеска по верху. Закрытый — под рольставнями."""
    w, h, ground = 7 * CELL, 306, 300
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 14, 206, 140, 162
    paint, rnd = tones(base), random.Random(name)
    # Витрина слева, окошко справа
    show, hatch, low, high = (x0 + 12, x0 + 118), (x0 + 130, x0 + 180), 58, 124
    letters, wide = text_mask(text, 2)
    sign_x, sign_y = (x0 + x1 - wide) // 2, tall - 8
    # Брызги с земли: неровная кромка, местами выше
    dirt, level = {}, 12
    for x in range(x0, x1 + 1):
        level = min(17, max(10, level + rnd.choice((-1, 0, 0, 0, 1))))
        dirt[x] = level
    goods = {}
    for shelf in range(3):
        x, gap = show[0] + 4 + rnd.randint(0, 6), rnd.randint(show[0] + 30, show[1] - 40)
        while x < show[1] - 9:
            size, up = rnd.choice((5, 6, 8)), rnd.choice((9, 11, 13))
            goods[(x, shelf)] = (size, up, rnd.choice(GOODS))
            x += size + rnd.choice((2, 2, 3))
            if gap and x > gap:
                x, gap = x + rnd.randint(5, 9), None

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        out[face & (b < np.array([dirt.get(int(k), 0) for k in a]))] = hexed(paint[2])
        out[face & ((a == x0 + 124) | (a == x1 - 7)) & (y < 126) & (y > 8)] = hexed(paint[1])
        for left, right in (show, hatch):
            frame = face & (a >= left - 3) & (a <= right + 3) & (b >= low - 3) & (b <= high + 3)
            pane = face & (a >= left) & (a <= right) & (b >= low) & (b <= high)
            out[frame] = "a9a69d"
            if not is_open:
                out[pane] = "8b8d8b"
                out[pane & (np.mod(b, 5) == 0)] = "686a69"
                out[pane & (np.mod(b, 5) == 1)] = "9da09e"
                out[pane & (b < low + 3)] = "5d5f5f"
                continue
            out[pane] = "2b3234"
            across = a - left - (b - low)
            if left == show[0]:
                for (gx, shelf), (size, up, k) in goods.items():
                    base_y = low + 4 + shelf * 21
                    thing = pane & (a >= gx) & (a < gx + size) & (b >= base_y) & (b < base_y + up)
                    out[thing] = k
                    if size > 5:
                        out[thing & (a > gx) & (a < gx + size - 1) & ((b == base_y + up // 2) | (b == base_y + up // 2 + 1))] = "c4bba6"
                shine(out, pane, across - 8)
                for shelf in range(3):
                    out[pane & (b == low + 3 + shelf * 21)] = "8c8779"
            else:
                out[pane & (b < low + 26)] = "3b4243"
                shine(out, pane & (a < (left + right) // 2) & (b > low + 26), across + 28)
                out[pane & (b == low + 26)] = "a9a69d"
                out[pane & (a == (left + right) // 2) & (b > low + 26)] = "a9a69d"
        return np.zeros(x.shape), list(out)

    # Рубероид полосами поперёк крыши, вокруг борт
    patches = [(rnd.randint(x0 + 14, x0 + 40), rnd.randint(64, 80), rnd.randint(24, 36), 20), (rnd.randint(x0 + 80, x0 + 105), rnd.randint(28, 44), rnd.randint(24, 40), 24)]

    def fascia(x, y, d, n):
        out = np.full(x.shape, None, object)
        face, top = n[2] < -0.6, n[1] > 0.6
        a, b, row = np.floor(x) - sign_x, sign_y - np.floor(y), np.floor(d * DEPTH)
        for i in np.where(face & (a >= 0) & (a < wide) & (b >= 0) & (b < 14))[0]:
            if (int(a[i]), int(b[i])) in letters:
                out[i] = "d2c9b0"
        inner = top & (np.floor(x) >= x0) & (np.floor(x) < x1) & (row >= 0) & (row < 118)
        deck = top & (np.floor(x) > x0) & (np.floor(x) < x1 - 1) & (row > 0) & (row < 117)
        out[inner] = "3f3d3a"
        out[deck] = "77756f"
        out[deck & (np.mod(row, 39) == 20)] = "605e5a"
        out[deck & (np.mod(row, 39) == 21)] = "85837c"
        for px, pd, across, along in patches:
            out[deck & (x > px) & (x < px + across) & (row > pd) & (row < pd + along)] = "6c6a65"
        # Тень трубы ложится вправо
        out[deck & (np.abs(row - 85 - (x - x1 + 34) * 0.25) < 5) & (x > x1 - 34) & (x < x1 - 12)] = "605e5a"
        out[deck & (row > 113)] = "605e5a"
        return np.zeros(x.shape), list(out)
    s.add(box(x0 + 3, x1 - 3, 0, 7, 3, deep - 3), tones("4b4844"), -0.6)
    s.add(box(x0, x1, 7, 134, 0, deep), paint, 0, front)
    # Полка у окошка
    s.add(box(hatch[0] - 5, hatch[1] + 5, low - 8, low - 4, -13, 0), tones("9b978c"), 0.2)
    s.add(box(x0 - 4, x1 + 4, 134, tall, -7, deep + 3), tones(shade(base, 0.8)), 0, fascia)
    # Труба вытяжки
    s.add(drum(x1 - 34, deep - 40, 7, tall, tall + 18), tones("8f9190"), 0)
    s.add(drum(x1 - 34, deep - 40, 10, tall + 18, tall + 22), tones("8f9190"), 0.3)
    finish(c, s, name, back=150, skirt=16)


def kiosks():
    kiosk("kiosk_green", "5c7360", "ПРОДУКТЫ", True)
    kiosk("kiosk_blue", "56708a", "КИОСК", True)
    kiosk("kiosk_closed", "8a7a5c", "ХЛЕБ", False)


if __name__ == "__main__":
    draw.OUT = OUT
    everything = {"stop": stop_front, "stop_back": stop_back, "stop_side": stop_side, "kiosks": kiosks}
    for name in sys.argv[1:] or everything:
        everything[name]()

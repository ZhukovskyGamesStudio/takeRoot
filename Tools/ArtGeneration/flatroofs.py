"""Плоские крыши многоэтажек и магазинов: рубероид с парапетом, заплаты и всё, что стоит наверху.
Запуск из корня: python Tools/ArtGeneration/flatroofs.py

Лист крыши режет RoofTiler.LaySheet, раскладка та же. Столбцы: левый край, середины с разной посыпкой,
начало рулона, правый край. Строки сверху вниз: дальний парапет, по две на каждый тон рубероида (без шва и со швом), запасная, передний парапет.
Масштаб крыши — клетки, 64 пикселя на метр. Образец — крыша девятиэтажки на улице Лацкова (Tools/CityReference/README.md)."""
import math
import os
import random
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image
import draw
import snow_marks as snow
from lowrise import noise
from courtyard import picker
from draw import Canvas
from solids import Scene, box, post
from yard import CELL, IRON_TONES, ROOFS, finish, shade

GRITS, TONES = 4, (0.965, 1, 1.03)
COLUMNS = 2 + GRITS + 1
# Прозрачные края листа не соседствуют с серединой: издали на стыке клеток подмешивается соседний пиксель листа
ROWS = 3 + 2 * len(TONES)
# Край парапета виден на столько: сверху его накрывает жесть, снаружи стена, изнутри на него заведён битум
CAP, SIDE, FACE_END, INNER = 11, 19, 30, 15
SHADE = 7
TAR = "3b3a3b"


def felt(c, base, rnd, is_seam=False, is_start=False, left=0, right=CELL - 1):
    c.rect(left, 0, right, CELL - 1, base)
    for _ in range(rnd.randint(4, 9)):
        c.dot(rnd.randint(left, right), rnd.randrange(CELL), shade(base, rnd.choice((0.93, 1.07))))
    if is_start:
        c.rect(0, 0, 1, CELL - 1, shade(base, 0.8))
        c.rect(2, 0, 2, CELL - 1, shade(base, 1.06))
    if is_seam:
        c.rect(left, CELL - 4, right, CELL - 4, shade(base, 1.06))
        c.rect(left, CELL - 3, right, CELL - 1, shade(base, 0.84))


def side_cap(c, cap, is_left, top=0, bottom=CELL - 1):
    """Жесть на боковом парапете. Свет слева, поэтому тень на рубероиде только от левого."""
    out = CELL - SIDE if is_left else SIDE - 1
    step = 1 if is_left else -1
    for i in range(CAP + 1):
        x = out + i * step
        c.rect(x, top, x, bottom, "343332" if i in (0, CAP) else shade(cap, 1.1) if i == 1 else shade(cap, 0.9) if i == CAP - 1 else cap)


def shade_left(c, base, top=0, bottom=CELL - 1):
    x = CELL - SIDE + CAP + 1
    c.rect(x, top, x + 1, bottom, shade(base, 0.62))


def face(c, kind, tone, left, right, corner=None):
    """Стена парапета снаружи, под жестью."""
    top = CAP + 1
    c.rect(left, top, right, FACE_END - 1, tone)
    if kind == "ribbed":
        # Рёбра шагом 8 пикселей: клетка делится на них без остатка
        for x in range(left, right + 1):
            k = x % 8
            c.rect(x, top, x, FACE_END - 1, shade(tone, 0.86 if k == 0 else 1.07 if k == 1 else 1))
    elif kind == "brick":
        for row, y in enumerate(range(top, FACE_END, 5)):
            for x in range(left, right + 1):
                brick = (x + row % 2 * 8) // 16
                is_mortar = (x + row % 2 * 8) % 16 == 15
                for j in range(5):
                    if y + j < FACE_END:
                        c.dot(x, y + j, shade(tone, 0.8) if is_mortar or j == 4 else shade(tone, (1, 0.95, 1.05)[(brick % 2 + row) % 3]))
    c.rect(left, top, right, top + 2, shade(tone, 0.62))
    c.rect(left, FACE_END - 1, right, FACE_END - 1, "343332")
    if corner is not None:
        c.rect(corner, top, corner, FACE_END - 1, "343332")


def mark(c, top, bottom, what, left=0, right=CELL):
    """Чем эти пиксели станут под снегом: snow_marks."""
    for y in range(top, bottom):
        for x in range(left, right):
            r, g, b, a = c.im.getpixel((x, y))
            if a > 200:
                c.im.putpixel((x, y), (r, g, b, what))


def mark_side(c, is_left, top=0):
    """Боковой парапет: шапка снега, внутри под левым тень, под правым узкая полоска."""
    line = CELL - SIDE if is_left else SIDE - 1 - CAP
    mark(c, top, CELL, snow.CREST, line, line + CAP + 1)
    mark(c, top, CELL, snow.UNDER, *((line + CAP + 1, line + CAP + 4) if is_left else (line - 1, line)))


def sheet(name, base, cap, kind, wall):
    rnd = random.Random(name)
    im = Image.new("RGBA", (COLUMNS * CELL, ROWS * CELL))

    def put(piece, column, row):
        im.paste(piece.im, (column * CELL, row * CELL))

    for column in range(COLUMNS):
        is_left, is_right = column == 0, column == COLUMNS - 1
        x0, x1 = CELL - SIDE if is_left else 0, SIDE - 1 if is_right else CELL - 1
        # Дальний парапет: жесть, стенка в битуме, под ней тень на рубероиде
        c = Canvas(CELL, CELL)
        felt(c, base, rnd, left=x0, right=x1)
        if is_left:
            shade_left(c, base)
        end = CAP + 1 + INNER
        c.rect(x0, 0, x1, CAP, cap)
        c.rect(x0, 0, x1, 0, "343332")
        c.rect(x0, 1, x1, 1, shade(cap, 1.1))
        c.rect(x0, CAP - 1, x1, CAP - 1, shade(cap, 0.9))
        c.rect(x0, CAP, x1, CAP, "2b2a2b")
        # На светлой крыше чёрная стенка читалась бы щелью
        tar = TAR if int(base[:2], 16) < 0x70 else shade(base, 0.62)
        c.rect(x0, CAP + 1, x1, end - 1, tar)
        c.rect(x0, CAP + 1, x1, CAP + 3, shade(tar, 0.8))
        # Ковёр закатан на стенку плавно
        c.rect(x0, end - 3, x1, end - 2, shade(tar, 1.16))
        c.rect(x0, end - 1, x1, end - 1, shade(tar, 0.85))
        c.rect(x0, end, x1, CELL - 1, shade(base, 0.74))
        if is_left or is_right:
            side_cap(c, cap, is_left, CAP)
            # Угол жести без шва
            side_cap(c, cap, is_left, 0, 0)
            line = CELL - SIDE if is_left else SIDE - 1
            c.rect(line, 0, line, CELL - 1, "343332")
            c.rect(line + (1 if is_left else -1), 1, line + (1 if is_left else -1), CELL - 1, shade(cap, 1.1))
            c.rect(min(line, line + (CAP - 1 if is_left else 1 - CAP)) + (2 if is_left else 0), CAP - 1, max(line, line + (CAP - 1 if is_left else 1 - CAP)) - (0 if is_left else 2), CAP, cap)
            c.rect(x0, 0, x1, 0, "343332")
        mark(c, CAP + 1, CAP + 11, snow.UNDER)
        mark(c, 0, CAP, snow.CREST)
        if is_left or is_right:
            mark_side(c, is_left, CAP + 1)
        put(c, column, 0)
        # Передний парапет: жесть и стена снаружи
        c = Canvas(CELL, CELL)
        c.rect(x0, 0, x1, CAP, cap)
        c.rect(x0, 0, x1, 0, "343332")
        c.rect(x0, 1, x1, 1, shade(cap, 1.1))
        c.rect(x0, CAP - 2, x1, CAP - 1, shade(cap, 0.84))
        c.rect(x0, CAP, x1, CAP, "343332")
        if is_left or is_right:
            line, inner = (CELL - SIDE, CELL - SIDE + CAP) if is_left else (SIDE - 1, SIDE - 1 - CAP)
            c.rect(min(line, inner) + 1, 0, max(line, inner) - 1, 1, cap)
            c.rect(line + (1 if is_left else -1), 0, line + (1 if is_left else -1), CAP - 1, shade(cap, 1.1))
            c.rect(line, 0, line, CAP, "343332")
        # Наружная стена на два пикселя уже жести: край жести свисает
        a, b = x0 + (2 if is_left else 0), x1 - (2 if is_right else 0)
        face(c, kind, wall, a, b, a if is_left else b if is_right else None)
        mark(c, 0, CAP, snow.CREST)
        mark(c, CAP, FACE_END, snow.BARE)
        put(c, column, ROWS - 1)
        for tone, k in enumerate(TONES):
            for is_seam in (False, True):
                c = Canvas(CELL, CELL)
                felt(c, shade(base, k), rnd, is_seam, column == COLUMNS - 2, x0, x1)
                if is_left:
                    shade_left(c, shade(base, k))
                if is_left or is_right:
                    side_cap(c, cap, is_left)
                    mark_side(c, is_left)
                put(c, column, 1 + tone * 2 + is_seam)
        # Запасная строка: без неё к последнему шву издали подмешивалась бы светлая жесть
        put(c, column, ROWS - 2)
    os.makedirs(f"{ROOFS}/flat", exist_ok=True)
    im.save(f"{ROOFS}/flat/{name}.png")


def sheets():
    # Стена парапета того же цвета, что фасад под ней (modern.py)
    sheet("flat_panel_blue", "565a5e", "8b979d", "ribbed", "a5a7a5")
    sheet("flat_panel_ochre", "5b554e", "93856a", "ribbed", "aeaba1")
    sheet("flat_new_brick", "545355", "7d5243", "plain", "b3a88f")
    sheet("flat_new_green", "555c55", "8d918b", "plain", "a9aaa4")
    sheet("flat_warm_sand", "58544f", "8f7f63", "plain", "ab9d7c")
    sheet("flat_warm_blue", "50565b", "7d8a94", "plain", "a7aaab")
    sheet("flat_panel_grey", "596059", "a5a49e", "ribbed", "a3a19a")
    sheet("flat_panel_beige", "5a5654", "938a80", "ribbed", "aba095")
    sheet("flat_panel_maroon", "555553", "9b9992", "ribbed", "a3a19a")
    sheet("flat_panel_moss", "5c6059", "8f8b80", "ribbed", "a7a296")
    sheet("flat_brick_red", "505154", "5f3a31", "brick", "84503f")
    sheet("flat_brick_yellow", "5f5a53", "7d5243", "brick", "84503f")
    sheet("flat_silicate", "5e5b59", "8f8d88", "brick", "98958c")
    sheet("flat_low_brick", "595653", "6b4a40", "brick", "84503f")
    sheet("flat_low_yellow", "57555a", "8f8a7c", "plain", "a08c5c")
    sheet("flat_low_pink", "5c5a55", "8d8480", "plain", "9b7565")
    sheet("flat_market", "85878a", "b2b1ac", "plain", "a8a7a1")


# ---------- Что стоит на крыше ----------

CONCRETE = "35322f", "5f5d57", "74726b", "85827b", "98958d", "a8a59c"
TARRED = "232223", "2f2e2f", "3a393a", "454445", "504f50", "5c5b5b"
TIN = "2f3234", "5d6163", "707577", "828789", "989d9e", "adb1b1"


def patch(name, w, h, seed, strips=1):
    """Заплата: куски рубероида внахлёст. Углы срезаны ножом, край кривой, из-под него местами вытек битум, один угол отстал.

    Нарисована для самой светлой крыши, под остальные её красит FlatRoofFurnisher. Старые швы закрывает. Полупрозрачны только битум вокруг и тень."""
    rnd = random.Random(seed)
    pad = 6
    c = Canvas(w + 2 * pad, h + 2 * pad)
    tar = (0x20, 0x1F, 0x20)
    share = h // strips

    def put(x, y, over):
        k = over[3] / 255
        c.im.putpixel((x + pad, y + pad), tuple(round(v * k + q * (1 - k)) for v, q in zip(over, (0x91, 0x92, 0x93))) + (255,))

    for i in range(strips):
        # Полосы нарезаны на глаз: разной длины и чуть разного тона
        dark = 0x30 + (0x0A * rnd.choice((-1, 0, 1)) if strips > 1 else 0)
        left, right = (rnd.randint(0, 12), w - 1 - rnd.randint(0, 12)) if strips > 1 else (0, w - 1)
        top, bottom = i * share - (9 if i else 0), (i + 1) * share - 1 if i < strips - 1 else h - 1
        # Ножом срезан один угол, остальные прямые
        cuts = [1] * 4
        cuts[rnd.randrange(3)] = rnd.randint(3, 6)

        def walk(length):
            """Кривизна края: длинные отрезки, между ними сдвиг на пиксель."""
            out, at = [], 0
            while len(out) < length:
                out += [at] * rnd.randint(9, 26)
                at = max(0, min(2, at + rnd.choice((-1, 1))))
            return out
        sides = [walk(w + 40) for _ in range(4)]

        def is_in(x, y):
            a, b = x - left - sides[2][max(0, y - top)], right - sides[3][max(0, y - top)] - x
            u, d = y - top - sides[0][max(0, x - left)], bottom - sides[1][max(0, x - left)] - y
            return min(a, b, u, d) >= 0 and a + u >= cuts[0] and b + u >= cuts[1] and a + d >= cuts[2] and b + d >= cuts[3]
        sheet = {(x, y) for x in range(left, right + 1) for y in range(top, bottom + 1) if is_in(x, y)}
        # Битум выступил по краю неровной кромкой, местами её нет
        def seep(length):
            out = []
            while len(out) < length:
                out += [rnd.choice((0, 1, 1, 2, 2, 3))] * rnd.randint(4, 15)
            return out
        seeps = [seep(w + h) for _ in range(4)]
        for side, (dx, dy) in enumerate(((0, -1), (0, 1), (-1, 0), (1, 0))):
            for x, y in sheet:
                if (x + dx, y + dy) in sheet:
                    continue
                for e in range(1, seeps[side][(x - left) if dy else (y - top)] + 1):
                    if (x + dx * e, y + dy * e) not in sheet:
                        c.im.putpixel((x + dx * e + pad, y + dy * e + pad), tar + (0x70,))
        for x, y in sheet:
            a = dark
            if (x, y + 1) not in sheet:
                a = 0x78
            elif (x, y - 1) not in sheet and noise(name, i, x // 13) < 0.4:
                a = 0
            elif (x + 1, y) not in sheet:
                a = 0x60
            put(x, y, (0, 0, 0, a))
        # Тень под краем
        for x, y in sheet:
            if (x, y + 1) not in sheet and i == strips - 1:
                c.dot(x + pad, y + 1 + pad, tar + (0x50,))
        # Выгорело пятнами, как ковёр вокруг
        for _ in range(2):
            cx, cy, a, b = rnd.randint(left, right), rnd.randint(top, bottom), rnd.randint(14, 30), rnd.randint(5, 10)
            bend = rnd.uniform(0, 6)
            for x, y in sheet:
                t = math.atan2((y - cy) / b, (x - cx) / a)
                if math.hypot((x - cx) / a, (y - cy) / b) < 0.9 + 0.14 * math.sin(3 * t + bend) + 0.08 * math.sin(5 * t) and (x, y + 1) in sheet and (x + 1, y) in sheet:
                    put(x, y, (0, 0, 0, dark - 0x12))
        for _ in range(len(sheet) // 260):
            x, y = rnd.choice(sorted(sheet)[::7])
            put(x, y, (0, 0, 0, dark + rnd.choice((-0x12, 0x14))))
        if i == strips - 1 and seed % 3 == 0:
            # Отставший угол: светлая изнанка и тень от неё
            x0, y0 = right - 9, bottom - 9
            for a in range(10):
                for b in range(10):
                    if (x0 + a, y0 + b) in sheet and a + b >= 10:
                        put(x0 + a, y0 + b, (0, 0, 0, 0x90) if a + b >= 13 else (0xC4, 0xC2, 0xBC, 0x38))
    c.save(name, flat="лист рубероида на крыше")


def patches():
    for i, (w, h, strips) in enumerate(((148, 60, 1), (84, 116, 2), (236, 64, 1), (72, 58, 1), (180, 122, 3))):
        patch(f"roof_patch_{i}", w, h, i + 3, strips)


def stain(name, w, h, seed, tones):
    """Пятно на ковре: где стояла вода, где выгорело. Полупрозрачное, потому что крыши разного цвета.

    tones — от края внутрь: доля ширины, где пятно начинается, и тон. У высохшей лужи край темнее середины."""
    rnd = random.Random(seed)
    phase = [rnd.uniform(0, 6.28) for _ in range(4)]
    c = Canvas(w, h)
    for y in range(h):
        for x in range(w):
            u, v = (x + 0.5) / w * 2 - 1, (y + 0.5) / h * 2 - 1
            t = math.atan2(v, u)
            edge = 0.76 + 0.11 * math.sin(2 * t + phase[0]) + 0.07 * math.sin(3 * t + phase[1]) + 0.04 * math.sin(7 * t + phase[2]) + 0.015 * math.sin(17 * t + phase[3])
            r = math.hypot(u, v) / edge
            for start, tone in tones:
                if r < start:
                    c.im.putpixel((x, y), tone)
    c.save(name, flat="пятно на рубероиде крыши")


def stains():
    dark, light = (0, 0, 0), (0xFF, 0xF6, 0xE6)
    puddle = (1, dark + (0x1A,)), (0.93, dark + (0x10,)), (0.74, dark + (0x09,)), (0.45, dark + (0x04,))
    faded = (1, light + (0x0C,)), (0.66, light + (0x16,))
    damp = (1, dark + (0x12,)), (0.58, dark + (0x1E,))
    # Нулевая ложится под воронку
    for i, (w, h, tones) in enumerate(((132, 84, puddle), (168, 60, faded), (118, 52, damp), (92, 64, faded), (156, 74, puddle), (200, 56, damp), (128, 76, faded))):
        stain(f"roof_stain_{i}", w, h, 40 + i, tones)


def on_roof(w, h, ground, parts, name, **options):
    c, s = Canvas(w, h), Scene(w, h, ground)
    parts(s)
    finish(c, s, name, **options)


def vent_shaft():
    """Вентшахта 150 на 90 см: оштукатуренный короб с битумным фартуком, под бетонной плитой 180 на 110 см проёмы с жалюзи."""
    def wall(x, h, d, n):
        front = n[2] < -0.5
        opening = lambda e: front & (h > 26 + e) & (h < 39 - e) & np.logical_or.reduce([(x > a + e) & (x < a + 26 - e) for a in (19, 49, 79)])
        return [(front & (h < 7), "3a393a"), (front & (np.floor(h) == 7), "4b4a49"),
                (opening(0), "55534e"), (opening(1), "1b1a1b"), (opening(1) & (np.mod(np.floor(h), 4) == 0), "57595a"), (front & (np.floor(h) == 38) & opening(0), "2f2e2c")]

    def slab(x, h, d, n):
        top = n[1] > 0.7
        front, wave = n[2] < -0.5, 2.5 * np.sin(x / 7) + 1.5 * np.sin(x / 3.1 + d / 5)
        # Сырость держится у стыка и дальнего края
        damp = top & ((d > 56 + wave + 5 * np.sin(x / 15) + np.maximum(0, x - 78) * 0.7) | (np.hypot((x - 71 - wave) / 1.5, d - 22 - wave) < 11) & (x > 63))
        return [(damp, "8c8981"), (top & (np.floor(x) == 63), "77746d"), (front & (np.floor(x) == 63), "55534e")]

    def parts(s):
        s.add(box(14, 110, 0, 42, 6, 62), CONCRETE, -0.5, picker(wall))
        s.add(box(4, 120, 42, 50, 0, 68), CONCRETE, 0.1, picker(slab))
    on_roof(140, 122, 112, parts, "roof_vent", back=90, skirt=40)


def oval(cx, cd, r, deep, h0, h1):
    return lambda x, h, d: np.maximum(np.hypot(x - cx, (d - cd) * r / deep) - r, np.maximum(h0 - h, h - h1))


def vent_pipe():
    """Труба канализационного стояка: 30 см, на ней жестяной зонт."""
    def parts(s):
        s.add(post(24, 14, 13, 0, 6), TARRED, 0.3)
        s.add(post(24, 14, 9, 0, 38), TIN, -0.6, lambda x, h, d, n: -1.5 * (h > 34))
        s.add(post(24, 14, 3, 38, 46), TIN, -1.4)
        # Зонт смотрит на нас краем: круг целиком читался бы леденцом на палочке
        s.add(oval(24, 14, 16, 8, 44, 48), TIN, -1.2)
        s.add(oval(24, 14, 15, 7, 48, 50), TIN, 0.5)
    on_roof(48, 84, 78, parts, "roof_pipe", back=40, skirt=26)


def drain():
    """Воронка внутреннего водостока: чугунный колпак 30 см с прорезями на прижимном кольце. Ковёр вокруг утоплен и всегда сырой."""
    c = Canvas(76, 58)
    for y in range(58):
        for x in range(76):
            t = math.atan2((y - 30) / 21, (x - 37) / 30)
            edge = 0.86 + 0.1 * math.sin(2 * t + 1) + 0.07 * math.sin(5 * t + 4) + 0.06 * math.sin(11 * t + 2)
            r = math.hypot((x - 37) / 30, (y - 30) / 21)
            if r < edge:
                c.im.putpixel((x, y), (0x14, 0x14, 0x16, 0x58 if r < edge - 0.34 - 0.08 * math.sin(7 * t) else 0x2E))
    s = Scene(76, 58, 40)

    def slots(x, h, d, n):
        a = np.arctan2(d - 11, x - 37)
        gap = np.mod(a * 12 / (2 * np.pi) + 0.25, 1) < 0.45
        # Рёбра сходятся к макушке
        return [(gap & (np.hypot(x - 37, d - 11) > 3.5) & (h > 2.6), "232122")]
    s.add(post(37, 11, 13, 0, 2), TIN, -1.2)
    s.add(post(37, 11, 10, 2, 7, 7), IRON_TONES, 0.4, picker(slots))
    # Листья, которые принесло водой
    for x, y, tone in ((20, 31, "6d5f45"), (21, 31, "6d5f45"), (21, 32, "5b4f3a"), (53, 34, "5d5a40"), (54, 34, "6b6350"), (54, 35, "5d5a40")):
        c.dot(x, y, tone)
    finish(c, s, "roof_drain", back=20, skirt=8)


def hatch():
    """Выход на крышу пятиэтажки: короб метр на метр двадцать, обитая жестью крышка с отбортовкой."""
    def lid(x, h, d, n):
        top = n[1] > 0.7
        edge = np.minimum(np.minimum(x - 4, 76 - x), np.minimum(d - 2, 74 - d))
        line = top & (np.abs(edge - 5.5) < 0.75)
        return [(line & (x < 40) & (d > 10), "adb1b1"), (line & ((x >= 40) | (d <= 10)), "7f8586"),
                # Петли у дальнего края
                (top & (d > 70) & (((x > 16) & (x < 24)) | ((x > 56) & (x < 64))), "4d5254")]

    def parts(s):
        s.add(box(8, 72, 0, 34, 6, 70), TARRED, 0.8, lambda x, h, d, n: -1.4 * (h > 31) + 0.8 * (h < 4))
        s.add(box(4, 76, 34, 41, 2, 74), TIN, -0.3, picker(lid))
        s.add(box(34, 46, 38, 40, 0.5, 2), IRON_TONES, 0)
    on_roof(92, 118, 112, parts, "roof_hatch", back=90, skirt=26)


def brick_chimney(name, tones, joints, sooty):
    """Толстая труба дома 1950-х: 120 на 70 см, кирпич, наверху выпуск в полкирпича и четыре канала."""

    def bond(x, h, d, n):
        row = np.floor(h / 5)
        joint = (np.mod(np.floor(h), 5) == 0) | (np.mod(np.floor(x + np.mod(row, 2) * 7), 14) == 0)
        # Кирпич разного обжига, каждый восьмой заметно темнее или светлее
        brick = np.mod(np.floor((x + np.mod(row, 2) * 7) / 14) * 37 + row * 23, 17)
        return [((brick == 3) & (n[2] < -0.5), tones[4]), ((brick == 11) & (n[2] < -0.5), tones[2]), (joint & (n[2] < -0.5), joints)]

    def flues(x, h, d, n):
        inside = lambda edge: np.logical_or.reduce([(x > a + edge) & (x < a + 14 - edge) for a in (10, 28, 46, 64)]) & (d > 12 + edge) & (d < 36 - edge) & (n[1] > 0.7)
        # Верх закопчён вокруг каналов, внутри видна дальняя стенка
        soot = (n[1] > 0.7) & (np.hypot((x - 44) / 2.1, d - 26 + 2 * np.sin(x / 5)) < 17.5)
        return [*bond(x, h, d, n), (soot, sooty), (inside(0), "8a8179"), (inside(2), "3f2c27"), (inside(2) & (d < 28), "151213")]

    def parts(s):
        s.add(box(8, 80, 0, 62, 4, 46), tones, 0, picker(bond))
        s.add(box(4, 84, 62, 74, 0, 50), tones, 0.3, picker(flues))
        # Жестяной фартук там, где труба выходит из шифера
        s.add(box(4, 84, 0, 5, 1, 48), TIN, -0.6)
    on_roof(108, 126, 120, parts, name, back=70, skirt=40)


def air_unit():
    """Наружный блок вентиляции магазина: 160 на 100 см, высота 110, сверху два вентилятора."""
    def look(x, h, d, n):
        top, front, out = n[1] > 0.7, n[2] < -0.5, []
        for cx in (34, 78):
            r, a = np.hypot(x - cx, d - 34), np.arctan2(d - 34, x - cx)
            well = top & (r < 19)
            out += [(top & (r < 20.5), "5d6163"), (well, "2f3436"), (well & (np.mod(a * 5 / (2 * np.pi) + r / 60, 1) < 0.42), "565c5f"),
                    (well & (np.abs(r - 12) < 0.8), "828789"), (well & ((np.abs(x - cx) < 0.9) | (np.abs(d - 34) < 0.9)), "828789"), (top & (r < 4), "9da2a2")]
        # Слева решётка, справа дверца с защёлкой
        slats = front & (h > 16) & (h < 60) & (x > 13) & (x < 66)
        out += [(slats & (np.mod(np.floor(h), 7) == 2), "4d5355"), (slats & (np.mod(np.floor(h), 7) == 3), "5d6163"), (slats & (np.mod(np.floor(h), 7) == 1), "989d9e")]
        door = front & (x > 71) & (x < 101) & (h > 13) & (h < 63)
        inner = front & (x > 72) & (x < 100) & (h > 14) & (h < 62)
        out += [(door & ~inner, "5d6163"), (front & (x > 74) & (x < 77) & (h > 34) & (h < 42), "2f3234")]
        return out

    def parts(s):
        for x in (12, 92):
            s.add(box(x, x + 8, 0, 8, 6, 62), IRON_TONES, 0)
        s.add(box(6, 106, 8, 70, 2, 66), TIN, 0.3, picker(look))
    on_roof(124, 146, 138, parts, "roof_unit", back=90, skirt=26)


if __name__ == "__main__":
    draw.OUT = "Assets/Sprites/Generated/Yard"
    sheets()
    patches()
    stains()
    vent_shaft()
    vent_pipe()
    drain()
    hatch()
    from yard import BRICK_LINE
    brick_chimney("chimney_wide", (BRICK_LINE, "5a3a32", "6b463c", "7d5449", "8a5f52", "96695b"), "5d3d34", "6b4a41")
    # На красном железе красный кирпич пропадает, там труба силикатная
    brick_chimney("chimney_wide_grey", ("38332e", "6d675d", "827b6f", "978f82", "a8a092", "b6ae9f"), "736c61", "77705f")
    air_unit()

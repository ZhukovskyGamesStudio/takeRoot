"""Двор пятиэтажки: балконы, машины, детская площадка. Запуск из корня: python Tools/ArtGeneration/courtyard.py [что рисовать]

Размеры в пикселях, 1 px = 1,56 см. Всё собирается из тел, см. solids.py."""
import random
import sys
import numpy as np
from PIL import Image
import solids
import draw
from draw import Canvas, WHITE, WHITE_EDGE, WHITE_HI, WHITE_LINE, WHITE_LOW, WHITE_MID
from solids import Scene, box, both, minus, post, rod_d, union
from yard import CELL, IRON_TONES, RED_TONES, WOOD_TONES, ground_shadow, shade
from yard import finish as finish_yard

CONCRETE_TONES = "35322f", "55524d", "66635d", "77736c", "8a867e", "9c978e"
# Круг на земле рисуется эллипсом 2:1, а не 1:0,87
FLAT = 0.5 / solids.DEPTH
GLASS, GLASS_HI, GLASS_LOW = "2c373d", "55666e", "222b30"


def tones(base):
    return tuple(shade(base, k) for k in (0.42, 0.66, 0.82, 1, 1.13, 1.26))


def clean(im):
    """Одинокий пиксель, у которого нет соседа того же цвета, становится таким же, как большинство вокруг."""
    source = im.copy()
    for y in range(1, im.height - 1):
        for x in range(1, im.width - 1):
            own = source.getpixel((x, y))
            around = [source.getpixel((x + a, y + b)) for a in (-1, 0, 1) for b in (-1, 0, 1) if a or b]
            if own[3] == 255 and own not in around and all(k[3] == 255 for k in around):
                im.putpixel((x, y), max(around, key=around.count))
    return im


def finish(c, scene, name, **options):
    im = clean(finish_yard(c, scene, None, **options))
    c.im, c.px = im, im.load()
    if name:
        c.save(name)
    return im


# ---------- Тела ----------

def rod(a, b, r):
    """Круглая труба между двумя точками (x, h, d)."""
    a, b = np.array(a, float), np.array(b, float)
    along = b - a

    def f(x, h, d):
        t = np.clip(((x - a[0]) * along[0] + (h - a[1]) * along[1] + (d - a[2]) * along[2]) / (along @ along), 0, 1)
        return np.sqrt((x - a[0] - along[0] * t) ** 2 + (h - a[1] - along[1] * t) ** 2 + (d - a[2] - along[2] * t) ** 2) - r
    return f


def arch(cx, h0, d0, radius, r):
    """Полукруглая дуга из трубы, стоит на земле."""
    return lambda x, h, d: np.maximum(np.hypot(np.hypot(x - cx, h - h0) - radius, d - d0) - r, -h)


def rounded(x0, x1, d0, d1, r):
    """Столб с прямоугольным основанием и скруглёнными углами."""
    cx, cd, hx, hd = (x0 + x1) / 2, (d0 + d1) / 2, (x1 - x0) / 2 - r, (d1 - d0) / 2 - r

    def f(x, h, d):
        qx, qd = np.abs(x - cx) - hx, np.abs(d - cd) - hd
        return np.hypot(np.maximum(qx, 0), np.maximum(qd, 0)) + np.minimum(np.maximum(qx, qd), 0) - r
    return f


def picker(rule):
    """Отметины по месту: rule(x, h, d, n) возвращает список (условие, цвет), последнее важнее."""
    def mark(x, h, d, n):
        colors = [None] * len(x)
        for where, k in rule(x, h, d, n):
            for i in np.where(where)[0]:
                colors[i] = k
        return np.zeros(x.shape), colors
    return mark


def drum(cx, cd, r, h0, h1, r_top=None):
    """Стоячий круглый предмет, верх которого виден эллипсом 2:1, как у готового арта."""
    r_top = r if r_top is None else r_top
    return lambda x, h, d: np.maximum(np.hypot(x - cx, (d - cd) / FLAT) - (r + (r_top - r) * np.clip((h - h0) / (h1 - h0), 0, 1)), np.maximum(h0 - h, h - h1))


# ---------- Машины ----------

BODY = tuple(f"{i:02x}00ff" for i in range(1, 7))
CHROME = "3d3d40", "66686b", "85878a", "a3a5a6", "b9bbbb", "cdcecc"
RUBBER = "17171a", "1e1e21", "26262a", "2f2f33", "3a3a3e", "47474b"
CAR_COLORS = {"cherry": "74332f", "beige": "a8986f", "white": "b3aea3", "blue": "4d6579", "green": "50624a"}


def car(model):
    """Классические жигули (sedan) и хетчбэк (hatch), капотом вправо. Ширина 161 см, высота 143 см."""
    w, h, ground, left = 9 * CELL, 192, 187, 13
    c, s = Canvas(w, h), Scene(w, h, ground)
    is_hatch = model == "hatch"
    length, wheels, belt, roof = (256, (46, 204), 55, 89) if is_hatch else (262, (59, 214), 55, 91)
    rear, rear_slope, front, front_slope = (12, 0.75, 194, 1.45) if is_hatch else (54, 0.7, 200, 1.0)
    pillars = (66, 122) if is_hatch else (124,)
    X = lambda x: x - left

    def shoulder(x, d):
        px = X(x)
        hood = np.clip((px - front) / (length - front), 0, 1)
        return belt - hood * (7 if is_hatch else 3) - np.clip((np.abs(px - length / 2) - length / 2 + 5) / 5, 0, 1) * 3

    def side_marks(x, y, d, n):
        px, side, top = X(x), n[2] < -0.6, n[1] > 0.6
        lines = np.zeros(px.shape, bool)
        for seam in ((188, 122, 60) if not is_hatch else (184, 118, 62)):
            lines |= np.floor(px) == seam
        middle = 34 if is_hatch else 41
        out = [(side & (y < 19), "5a5347"), (side & lines & (y > 18) & (y < belt - 2), BODY[1]),
               (side & (np.floor(y) == middle) & (px > 5) & (px < length - 5), "2a2a2d" if is_hatch else "b4b5b3")]
        if is_hatch:
            out.append((side & (np.abs(y - middle) < 2.5) & (px > 5) & (px < length - 5), "2f2f33"))
        for handle in (128, 66) if not is_hatch else (124, 68):
            out.append((side & (np.floor(y) == 48) & (px > handle) & (px < handle + 8), "1f1f22" if is_hatch else "c6c7c4"))
        out += [(side & (px > length - 8) & (y > 37) & (y < 45), "b0702c"), (side & (px < 7) & (y > 36) & (y < 48), "a83a30")]
        # Капот и багажник
        out += [(top & ((np.floor(px) == front + 5) | (px > front + 5) & (px < length - 6) & ((np.abs(d - 9) < 0.7) | (np.abs(d - 94) < 0.7))), BODY[1])]
        if not is_hatch:
            out.append((top & ((np.floor(px) == rear - 6) | (px < rear - 6) & (px > 5) & ((np.abs(d - 9) < 0.7) | (np.abs(d - 94) < 0.7))), BODY[1]))
        return out

    under = both(rounded(left, left + length, 0, 103, 12), lambda x, y, d: np.maximum(14 - y, y - shoulder(x, d)))
    for wheel in wheels:
        under = minus(under, rod_d(left + wheel, 19, 23, -5, 24))
    s.add(box(left + 12, left + length - 12, 9, 40, 8, 95), RUBBER, -1, seam=False)
    s.add(under, BODY, 0, picker(side_marks), merge="body")

    def cabin(x, y, d):
        px, up = X(x), y - belt + 1
        slope = lambda v, k: v / np.hypot(1, k)
        return np.maximum.reduce([slope(rear + up * rear_slope - px, rear_slope), slope(px - front + up * front_slope, front_slope), slope(3 + up * 0.24 - d, 0.24),
                                  slope(d - 100 + up * 0.24, 0.24), y - roof, belt - 3 - y])

    def cabin_marks(x, y, d, n):
        px, up = X(x), y - belt + 1
        side = n[2] < -0.6
        from_rear, from_front = px - rear - up * rear_slope, front - up * front_slope - px
        pane = side & (from_rear > 6) & (from_front > 6) & (y > belt + 2) & (y < roof - 5)
        for p in pillars:
            pane &= np.abs(px - p) > 2.5
        inner = (d > 4 + up * 0.24 + 5) & (d < 99 - up * 0.24 - 5)
        # Границы стекла — ровные столбцы: по высоте край получался пунктиром
        column, tall = np.floor(px), roof - belt
        front_edge, rear_edge = np.floor(front - 4 * front_slope), np.floor(rear + 4 * rear_slope)
        shield = (n[0] > 0.35) & inner & (column <= front_edge) & (column >= np.ceil(front - (tall - 3) * front_slope))
        back = (n[0] < -0.35) & inner & (column >= rear_edge) & (column <= np.floor(rear + (tall - 3) * rear_slope))
        streak = lambda t: (np.mod(t, 46) < 5) | (np.abs(np.mod(t, 46) - 9) < 1)
        glass = pane | shield | back
        # У стекла, где кабина встаёт на капот, уже тон капота
        seat = (np.abs(n[0]) > 0.35) & (column >= np.floor(front - 1.5 * front_slope))
        return [(y < roof - 1, BODY[3]), (seat, BODY[4]), (side & (np.floor(y) == roof - 2), BODY[4]), (glass, GLASS), (pane & (y > roof - 9), GLASS_LOW), (pane & streak(px - up * 0.9 + 8), GLASS_HI),
                (shield & streak(d * 0.9 + px * 0.6 + 20), GLASS_HI), (back & streak(d * 0.9 + px * 0.6), GLASS_HI),
                (shield & (np.abs(up - 4 - np.mod(d, 44) * 0.12) < 0.8) & (np.mod(d, 44) > 8) & (np.mod(d, 44) < 38), "19191c")]
    s.add(cabin, BODY, 0, picker(cabin_marks), seam=False, merge="body")

    for wheel in wheels:
        cx = left + wheel
        s.add(rod_d(cx, 19, 19, 2, 20), RUBBER, 0)
        s.add(rod_d(cx, 19, 11.5, 1, 20), CHROME, -0.6, picker(lambda x, y, d, n, cx=cx: [
            (np.abs(np.hypot(x - cx, y - 19) - 8.2) < 0.8, "55575a"), (np.hypot(x - cx, y - 19) < 3, "55575a"),
            *[(np.hypot(x - cx - 5.6 * np.cos(a), y - 19 - 5.6 * np.sin(a)) < 0.9, "3d3d40") for a in np.arange(0, 6.2, np.pi / 2)]]), seam=False)
    bumper = RUBBER if is_hatch else CHROME
    for x0, x1 in ((-5, 9), (length - 8, length + 6)):
        s.add(rounded_box(left + x0, left + x1, 24, 33, 1, 102, 4), bumper, 0)
    # Наружное зеркало
    s.add(box(left + front - 13, left + front - 7, belt + 1, belt + 7, -6, -1), RUBBER if is_hatch else CHROME, 0)
    im = finish(c, s, None, back=112, skirt=14)
    # Блик вдоль кромки капота без разрывов на ступеньках
    top, side, light = (solids.color(BODY[k]) for k in (4, 3, 5))
    for x in range(left + front + 7, left + length - 6):
        for y in range(h - 1):
            if im.getpixel((x, y)) == top and im.getpixel((x, y + 1)) == side:
                im.putpixel((x, y), light)
    tidy_car(im, is_hatch)
    for name, base in CAR_COLORS.items():
        paint = {solids.color(k): solids.color(v) for k, v in zip(BODY, tones(base))}
        out = im.copy()
        out.putdata([paint.get(p, p) for p in im.getdata()])
        c.im = out
        c.has_top = True
        c.save(f"car_{model}_{name}")


def tidy_car(im, is_hatch):
    """Точки, которые на скруглённых углах кузова уходят на соседний ряд, и тень колёс ровно под колёсами."""
    top, side, corner, light = (solids.color(BODY[k]) for k in (4, 3, 2, 5))
    if is_hatch:
        for y in (149, 150):
            for x in (*range(18, 25), *range(257, 264)):
                if im.getpixel((x, y)) in (solids.color("2f2f33"), solids.color("2a2a2d")):
                    im.putpixel((x, y), corner if x > 258 else side)
    else:
        chrome = solids.color("b4b5b3")
        for x in range(20, 267):
            for y in (144, 146):
                if im.getpixel((x, y)) == chrome:
                    im.putpixel((x, y), corner if x > 264 else side)
        for x in (20, 21, 266):
            im.putpixel((x, 145), chrome)
        for spot, tone in (((263, 133), light), ((263, 134), side), ((268, 127), top)):
            im.putpixel(spot, tone)
    # Порог одного тона до самой арки
    for y in range(168, 172):
        for x in range(30, 260):
            if im.getpixel((x, y)) in (side, top, light) and solids.color("5a5347") in (im.getpixel((x - 1, y)), im.getpixel((x + 1, y))):
                im.putpixel((x, y), solids.color("5a5347"))
    # Свет светит чуть сбоку, но отражённая машина стоит рядом с обычной: тень без сдвига
    for y in range(168, im.height):
        shaded = [x for x in range(im.width) if 0 < im.getpixel((x, y))[3] < 255]
        if not shaded:
            continue
        dark = im.getpixel((shaded[0], y))
        mask = {x for x in range(shaded[0], shaded[-1] + 1) if im.getpixel((x, y))[3] > 0}
        for x in range(im.width - 4):
            if im.getpixel((x, y))[3] < 255:
                im.putpixel((x, y), dark if x + 4 in mask else (0, 0, 0, 0))


def rounded_box(x0, x1, h0, h1, d0, d1, r):
    return both(rounded(x0, x1, d0, d1, r), lambda x, h, d: np.maximum(h0 - h, h - h1))


# ---------- Детская площадка ----------

BLUE_IRON, YELLOW_IRON, GREEN_IRON, RED_IRON = tones("4b6a80"), tones("a88a43"), tones("536b4c"), tones("83423a")
STEEL = "3f4347", "6a6f73", "858b8e", "9fa5a7", "b4b9ba", "c8cccb"
SAND = "6f5c3a", "8f7a50", "a08a5c", "b09a6a", "bda877", "c8b484"


def worn(seed, x0, x1, h0, h1, count=16):
    """Облупленная краска: сколы, под ними ржавчина."""
    rnd = random.Random(seed)
    spots = [(rnd.uniform(x0, x1), rnd.uniform(h0, h1), rnd.uniform(1, 2.6)) for _ in range(count)]

    def rule(x, h, d, n):
        return [(np.hypot((x - a) * 1.2, h - b) < r, "5d4032") for a, b, r in spots]
    return picker(rule)


def swing():
    """Качели на двоих: рама из труб высотой 2,1 м, сиденья на жёстких тягах."""
    w, h, ground = 6 * CELL, 222, 214
    c, s = Canvas(w, h), Scene(w, h, ground)
    top, deep, middle = 134, 84, 42
    for x in (14, 178):
        for d in (0, deep):
            # Задняя стойка расставлена шире, иначе она прячется за передней
            foot = x if d == 0 else x + (9 if x < 90 else -9)
            s.add(rod((foot, 0, d), (x, top, middle), 2.6), BLUE_IRON, 0 if d == 0 else -0.4, worn(x + d, x - 4, x + 9, 0, top))
    s.add(rod((10, top, middle), (182, top, middle), 3), BLUE_IRON, 0.2, worn(5, 10, 182, top - 3, top + 3))
    # Одно сиденье чуть качнулось
    for x, lean in ((36, 0), (112, 9)):
        for side in (0, 42):
            for d in (-9, 9):
                s.add(rod((x + side, top - 2, middle), (x + side, 36, middle + d + lean), 1.1), IRON_TONES, 0.6, seam=False, casts=False)
        for i in range(4):
            s.add(box(x - 2, x + 44, 33, 36, middle - 11 + i * 6 + lean, middle - 6 + i * 6 + lean), (RED_TONES, YELLOW_IRON)[i % 2], 0.2)
        s.add(rod((x, 62, middle + 14 + lean), (x + 42, 62, middle + 14 + lean), 1.3), IRON_TONES, 0.4)
    finish(c, s, "swing", back=110, skirt=14, under=ground_shadow((w, h), (60, 180, 23, 6), (137, 176, 23, 6)))


def slide():
    """Горка: площадка на высоте 1,4 м, слева лесенка, справа жестяной скат с бортами."""
    w, h, ground = 8 * CELL, 172, 166
    c, s = Canvas(w, h), Scene(w, h, ground)
    deck, near, far = 90, 2, 38
    for x in (58, 88):
        for d in (near + 2, far - 2):
            # Задние стойки внизу расставлены, иначе от них видна одна тень
            foot = x if d < far / 2 else x + 8
            s.add(rod((foot, 0, d), (x, deck, d), 2.2), GREEN_IRON, 0 if foot == x else -0.4, worn(x + d, x - 3, x + 3, 0, deck + 30, 8), merge="frame")
            s.add(rod((x, deck, d), (x, deck + 36, d), 2.2), GREEN_IRON, 0, worn(x + d, x - 3, x + 3, 0, deck + 30, 8), merge="frame")
    for d in (near + 2, far - 2):
        s.add(rod((58, deck + 36, d), (88, deck + 36, d), 2.2), GREEN_IRON, 0.3)
        s.add(rod((58, deck + 18, d), (88, deck + 18, d), 1.4), GREEN_IRON, 0)
        # Лесенка
        s.add(rod((14, 0, d), (58, deck + 2, d), 2.4), GREEN_IRON, 0)
        s.add(rod((16, 34, d), (58, deck + 34, d), 1.7), GREEN_IRON, 0.2)
        s.add(rod((16, 34, d), (16, 4, d), 1.7), GREEN_IRON, 0)
    for i in range(6):
        k = (i + 0.6) / 6.4
        s.add(box(14 + 44 * k - 2.6, 14 + 44 * k + 2.6, (deck + 2) * k - 0.8, (deck + 2) * k + 0.8, near + 3, far - 3), WOOD_TONES, 0.4)
    s.add(box(55, 92, deck - 3, deck, near, far), WOOD_TONES, 0.4)

    # Скат: круто, потом полого у земли
    def path(x):
        k = np.clip((x - 90) / 138, 0, 1)
        return 15 + (deck - 15) * np.where(k < 0.82, 1 - k / 0.82 * 0.94, 0.06 * (1 - (k - 0.82) / 0.18))
    inside = lambda x, h, d: np.maximum.reduce([90 - x, x - 230, h - path(x), path(x) - 3.5 - h, near + 2 - d, d - far + 2])
    s.add(inside, STEEL, 0.4, picker(lambda x, h, d, n: [(n[1] > 0.3, STEEL[4]), ((n[1] > 0.3) & (np.abs(d - 13) < 1), STEEL[5]), ((n[1] > 0.3) & (np.abs(d - 27) < 0.7), STEEL[2])]))
    for d0 in (near - 0.5, far - 2.5):
        s.add(lambda x, h, d, d0=d0: np.maximum.reduce([90 - x, x - 230, h - path(x) - 7, path(x) - 5 - h, d0 - d, d - d0 - 3]), GREEN_IRON, 0.1, worn(int(d0) + 9, 90, 230, 10, 90, 18))
    for x, top in ((168, 40), (222, 12)):
        for d in (near + 1, far - 1):
            s.add(rod((x if d < far / 2 else x - 8, 0, d), (x, top, d), 2), GREEN_IRON, -0.4)
    # Под жёлобом тень тянется от площадки до нижнего конца
    under = ground_shadow((w, h), (80, 150, 20, 8), (112, 150, 30, 6), (140, 150, 40, 7), (175, 150, 45, 9), (205, 150, 31, 12))
    finish(c, s, None, back=60, skirt=14, under=under)
    # Поручень у нижней ступени стыкуется со стойкой без утолщения
    for y in range(130, 137):
        for x in (12, 13):
            c.im.putpixel((x, y), (0, 0, 0, 0))
        c.im.putpixel((14, y), solids.color(GREEN_IRON[0]))
    # Углы тени под концом жёлоба срезаны ступеньками
    end = [(x, y) for x in range(208, w) for y in range(h) if 0 < c.im.getpixel((x, y))[3] < 255]
    right, top, low = max(x for x, y in end), min(y for x, y in end if x > 228), max(y for x, y in end)
    for x, y in end:
        if min(right - x + y - top, right - x + low - y, x - 208 + low - y) // 2 < 2:
            c.im.putpixel((x, y), (0, 0, 0, 0))
    c.save("slide")


def sandbox():
    """Песочница 2×2 м с грибком: борта из досок, по углам сиденья."""
    w, h, ground = 5 * CELL, 214, 208
    rnd = random.Random(4)
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep = 14, 146, 128
    bumps = [(rnd.uniform(x0 + 20, x1 - 20), rnd.uniform(18, deep - 18), rnd.uniform(9, 17), rnd.uniform(1, 3)) for _ in range(9)]
    pile = lambda x, d: 4 + sum(k * np.exp(-((x - a) ** 2 + (d - b) ** 2) / r ** 2) for a, b, r, k in bumps)
    s.add(lambda x, h, d: np.maximum.reduce([x0 + 2 - x, x - x1 + 2, 2 - d, d - deep + 2, h - pile(x, d)]), SAND, 0, seam=False,
          mark=picker(lambda x, h, d, n: [(((x - 90) / 50) ** 2 + ((ground - h - solids.DEPTH * d - 150) / 20) ** 2 < 1, "b09a6a")]))
    s.board(x0, x1, 0, 17, 0, 4, tones("7d5a34"), rnd, marks=3, wear=0)
    s.board(x0, x1, 0, 17, deep - 4, deep, tones("7d5a34"), rnd, marks=3)
    for x in (x0, x1 - 4):
        s.add(box(x, x + 4, 0, 17, 4, deep - 4), tones("7d5a34"), 0)
    # Сиденья: доска поверх борта спереди и сзади
    for d, paint in ((-3, BLUE_IRON), (deep - 12, RED_IRON)):
        s.board(x0 - 3, x1 + 3, 17, 20, d, d + 14, paint, rnd, marks=2)
    # Грибок
    cx, cd = 80, 70
    s.add(drum(cx, cd, 4.2, 0, 104), tones("a39c8c"), 0)
    low, high, wide = 92, 124, 54
    # Шляпа — пологий конус со скруглённой макушкой и загнутым краем
    hat = lambda x, h, d: np.maximum(np.hypot(x - cx, (d - cd) / FLAT) - wide * np.sqrt(np.clip(1 - (h - low - 4) / (high - low - 4), 0, 1)), np.maximum(low - h, h - high))
    dots = [(cx + a, cd + b * FLAT, r) for a, b, r in ((-30, -22, 6), (-4, -36, 6), (26, -26, 7), (6, -6, 6), (-24, 14, 5), (32, 8, 5))]
    red = tones("8a3f36")

    def hat_marks(x, h, d, n):
        u, v = (x - cx) / wide, (h + solids.DEPTH * d - 155) / 30
        return [(h > low, red[4]), ((u + 0.2) ** 2 + (v - 0.2) ** 2 > 1.02, red[3]), ((u + 0.32) ** 2 + (v - 0.34) ** 2 > 1.5, red[2])] + \
               [((np.hypot(x - a, (d - b) / FLAT) < r) & (h > low + 5), "c4bba9") for a, b, r in dots]
    s.add(hat, red, 0, picker(hat_marks), casts=False)
    # Забытые ведёрко и куличики
    s.add(drum(38, 34, 5.5, 4, 16, 7.5), tones("4d6f8a"), 0.2)
    s.add(drum(38, 34, 5.6, 15, 16.5), tones("2e4557"), -1.2, seam=False)
    for a, b in ((58, 30), (72, 42)):
        s.add(drum(a, b, 7, 3, 16, 5), SAND, 0.6)
    im = finish(c, s, None, back=150, skirt=14)
    # Обводка ведра своя, а не песочная
    for x in range(28, 48):
        for y in range(156, 178):
            if im.getpixel((x, y)) == solids.color(SAND[0]):
                im.putpixel((x, y), solids.color("202d36"))
    # Кромка доски своего цвета, у ведра закрыто дно, куличи не цепляются друг за друга
    line, pail, shade_tone = solids.color(SAND[0]), solids.color("202d36"), solids.color("b09a6a")
    for x in range(28, 48):
        im.putpixel((x, 177), line)
    for x in range(34, 41):
        im.putpixel((x, 176), pail)
    for spot in ((64, 165), (79, 165)):
        im.putpixel(spot, shade_tone)
    for x in range(65, 79):
        im.putpixel((x, 168 if x in (65, 66, 77, 78) else 169), line)
    c.save("sandbox")


def climbing_arch():
    """Лазалка дугой: две дуги из трубы и перекладины между ними, высота 1,5 м."""
    w, h, ground = 7 * CELL, 146, 140
    c, s = Canvas(w, h), Scene(w, h, ground)
    cx, radius, near, far = 112, 94, 3, 43
    paints = RED_IRON, YELLOW_IRON, BLUE_IRON, GREEN_IRON
    for i, a in enumerate(np.linspace(0.42, np.pi - 0.42, 11)):
        x, y = round(cx + radius * np.cos(a)), radius * np.sin(a)
        s.add(rod((x, y, near), (x, y, far), 2.05), paints[i % 4], 0.2)
    for d in (near, far):
        s.add(arch(cx, 0, d, radius, 2.5), YELLOW_IRON if d == near else BLUE_IRON, 0.1, worn(int(d), cx - radius, cx + radius, 0, radius, 34))
    finish(c, s, "climbing_arch", back=60, skirt=14)


def carpet_rack():
    """Выбивалка: перекладина на двух столбах, на ней оставили ковёр."""
    w, h, ground = 6 * CELL, 124, 117
    c, s = Canvas(w, h), Scene(w, h, ground)
    top, d0 = 98, 6
    for x in (12, 180):
        s.add(rod((x, 0, d0), (x, top, d0), 3), GREEN_IRON, 0, worn(x, x - 4, x + 4, 0, top, 10), merge="frame")
        s.add(rod((x + (13 if x < 90 else -13), 0, d0 + 8), (x, 42, d0 + 1), 1.8), GREEN_IRON, -0.4)
    s.add(rod((8, top, d0), (184, top, d0), 3), GREEN_IRON, 0.2, worn(3, 8, 184, top - 3, top + 3), merge="frame")
    a, b, low = 54, 138, 32
    rug = tones("7d3a34")

    def pattern(x, h, d, n):
        u, v = x - (a + b) / 2, h - (low + top - 2) / 2
        edge = np.minimum(np.minimum(x - a, b - x), np.minimum(h - low, top - 2 - h))
        diamond = np.abs(u) / 26 + np.abs(v) / 24
        return [((edge > 4) & (edge < 9), "3e4a55"), ((edge > 5.5) & (edge < 7.5) & (np.mod(np.floor(x + h), 6) < 2), "b39a68"), 
                ((diamond < 1) & (n[2] < -0.5), "3e4a55"), ((diamond < 0.8) & (n[2] < -0.5), "94503f"), ((diamond < 0.45) & (n[2] < -0.5), "b39a68"), ((diamond < 0.25) & (n[2] < -0.5), "5d2b28"), (np.floor(edge) == 9, "b39a68")]
    s.add(box(a, b, low, top + 3.5, d0 - 4.6, d0 - 2.6), rug, 0.3, picker(pattern), seam=False)
    s.add(box(a, b, top + 2.2, top + 4.2, d0 - 4.6, d0 + 4.6), rug, 0.3, seam=False)
    s.add(box(a, b, low + 14, top + 3.5, d0 + 2.6, d0 + 4.6), rug, -0.6, seam=False)
    for x in range(a + 1, b, 3):
        c.rect(x, ground - low - 1, x, ground - low + 1, "a9997a")
    finish(c, s, "carpet_rack", back=30, skirt=14, under=ground_shadow((w, h), (99, 110, 40, 4)))


# ---------- Балконы ----------

BALCONY_W, BALCONY_DEPTH, SLAB, RAIL = 6 * CELL, 51, 10, 64
# Место под рисунком для тени. Вместе с плитой и её глубиной ровно две клетки
BELOW = 10


def balcony(name, seed, panel=None, corrugated=False, has_siding=False, is_glazed=False, things=(), hung=(), painted=None, window="a79f92", sashes=4, is_new=False):
    """Балкон глубиной 80 см: плита торчит из стены, перила метр высотой. Рисунок из слоёв: позади человека — плита и вещи,
    впереди — перила и остекление. Опора нижнего края одна на все слои."""
    height = round(SLAB + (150 if is_glazed else RAIL + 24) + BALCONY_DEPTH * solids.DEPTH) + 2 + BELOW
    ground = height - BELOW
    rnd = random.Random(seed)
    x0, x1, far, top = 3, BALCONY_W - 3, BALCONY_DEPTH, SLAB + RAIL
    chips = [(rnd.uniform(x0 + 8, x1 - 8), rnd.uniform(0, SLAB), rnd.uniform(1.5, 3.5)) for _ in range(0 if is_new else 5)]
    near = 3

    # Каждый слой рисуется целиком, как будто остальных нет: сквозь полупрозрачные перила видно то, что за ними
    def draw_layer(*parts):
        s = Scene(BALCONY_W, height, ground)
        for part in parts:
            part(s)
        return clean(s.render(back=far + 4, skirt=0))

    def slab(s):
        s.add(box(x0 - 2, x1 + 2, 0, SLAB, 0, far), CONCRETE_TONES, 0, picker(lambda x, h, d, n: [((np.hypot((x - a) / 1.8, h - b) < r) & (n[2] < -0.5), "5d5a54") for a, b, r in chips]), casts=False)

    frame = tones("6d6f6a") if panel is None else tones(shade(panel, 0.72))
    handrail = WOOD_TONES if panel is None else frame

    def posts(s):
        for x in (x0 + 2, (x0 + x1) / 2, x1 - 2):
            s.add(box(x - 1.6, x + 1.6, SLAB, top - 3, near - 1.5, near + 1.5), frame, 0)

    def railing(s):
        s.add(box(x0, x1, top - 3, top, near - 2.5, near + 2.5), handrail, 0.5, merge="rail")
        if not is_glazed:
            for x in (x0, x1 - 5):
                s.add(box(x, x + 5, top - 3, top, near, far), handrail, 0.5, merge="rail")

    def filling(s):
        if panel is None:
            s.add(box(x0, x1, SLAB + 5, SLAB + 7, near - 1, near + 1), frame, 0, line="595b57")
            # Прут тоньше трёх пикселей: обводка съела бы его целиком
            for x in np.arange(x0 + 9, x1 - 5, 7.4):
                if abs(x - (x0 + x1) / 2) < 5:
                    continue
                s.add(box(round(x) - 1, round(x) + 1, SLAB + 5, top - 3, near - 1, near + 1), frame, 0.2, line="595b57", seam=False)
        else:
            ribs = (lambda x, h, d, n: (-1.1 * (np.mod(np.floor(h), 8) == 3) + 0.5 * (np.mod(np.floor(h), 8) == 4)) * (n[2] < -0.5)) if has_siding else (lambda x, h, d, n: 0.75 * np.sin((x - x0) / 9 * 2 * np.pi) * (n[2] < -0.5)) if corrugated else None if is_new else worn(seed, x0, x1, SLAB, top, 9)
            s.add(box(x0, x1, SLAB + 3, top - 4, near - 0.5, near + 1), tones(panel), 0, ribs)
        if is_glazed:
            wood = tones(window)
            for x in np.linspace(x0 + 2, x1 - 2, sashes + 1):
                s.add(box(x - 2, x + 2, top, roof_at, near - 1.5, near + 1.5), wood, 0, merge="window")
            for h in (top + 1.5, top + 62, roof_at - 2):
                s.add(box(x0, x1, h - 1.8, h + 1.8, near - 1.8, near + 1.8), wood, 0.2, merge="window")
            # Крыша из трёх листов жести внахлёст
            shift = seed * 23 % 62 if is_new else 0
            sheet = lambda x, k: np.mod(np.floor(x - x0 + shift), 62) == k
            s.add(box(x0 - 1, x1 + 1, roof_at, roof_at + 1.5, near - 4, far), tones("7b7f80"), 0.3,
                  picker(lambda x, h, d, n: [((n[1] > 0.7) & sheet(x, 61) & (x < x1 - 3), "5b5f60"), ((n[1] > 0.7) & sheet(x, 0) & (x > x0 + 3) & (x < x1 - 3), "a9aeae")]))

    roof_at = SLAB + 150
    # Вещи стоят отдельными слоями: у каждой свой ровный контур до самого низа
    back = draw_layer(slab)
    for thing in things:
        back.alpha_composite(draw_layer(lambda s: thing(s, near + 3, far)))
    front = draw_layer(lambda s: [thing(s, near + 3, far) for thing in hung])
    if panel is None:
        # Поручень лежит поверх прутьев, и его кромка нигде не рвётся
        for layer in (filling, posts, railing):
            front.alpha_composite(draw_layer(layer))
    else:
        front.alpha_composite(draw_layer(posts, railing, filling))
    for x in (14, 177) if hung else ():
        for y in (36, 37):
            front.putpixel((x, y), solids.color("262429"))
    if is_glazed:
        for x in range(x0 + 4, x1 - 4):
            for y in range(ground - roof_at + 3, ground - top - 5):
                if front.getpixel((x, y))[3] == 0:
                    t = (x + (y - ground + roof_at) * 0.9) % 74 if not is_new else 99
                    front.putpixel((x, y), solids.color("8b999f")[:3] + (0x90,) if t < 6 or 10 < t < 12 else solids.color(GLASS)[:3] + (0x9A,))
    if is_new:
        age_loggia(front, seed, panel, is_glazed, sashes, x0, x1, ground, top, roof_at)
    if painted:
        painted(back)
    # Тень под плитой на стене нижнего этажа
    for y in range(ground, ground + 8):
        for x in range(x0 + 1, x1 + 2):
            back.putpixel((x, y), (0, 0, 0, 0x50 if y < ground + 5 else 0x28))
    back.save(f"{OUT_WALL}/{name}_back.png")
    front.save(f"{OUT_WALL}/{name}_front.png")


def age_loggia(front, seed, panel, is_glazed, sashes, x0, x1, ground, top, roof_at):
    """То, чем одна лоджия отличается от другой: свой блик в паре створок, тень под крышей, стыки и потёки на глухом низе."""
    rnd = random.Random(seed * 71)

    def darken(x, y, k):
        r, g, b, a = front.getpixel((x, y))
        if a:
            front.putpixel((x, y), (round(r * k), round(g * k), round(b * k), min(255, a + (30 if a < 255 else 0))))

    if is_glazed:
        lintel, sill, transom = ground - roof_at + 3, ground - top - 5, ground - top - 62
        lines = [round(x) for x in np.linspace(x0 + 2, x1 - 2, sashes + 1)]
        for i in rnd.sample(range(sashes), max(1, sashes // 2)):
            left, right = lines[i] + 3, lines[i + 1] - 3
            start = left + rnd.randint(12, 26)
            for y in range(transom + 6, sill - 6):
                for x in range(left, right):
                    t = x + (y - transom) * 0.9 - start
                    if front.getpixel((x, y))[3] == 0x9A and (0 <= t < 6 or 10 <= t < 12):
                        front.putpixel((x, y), solids.color("717d81")[:3] + (0x9A,))
        for y in range(lintel, lintel + 5):
            for x in range(x0 + 1, x1 - 1):
                darken(x, y, 0.62 if y < lintel + 3 else 0.8)
    else:
        # Крашеный поручень темнее стены за ним
        for y in range(ground - top + 3):
            for x in range(front.width):
                darken(x, y, 0.72)
    # Глухой низ: тень поручня, стык листов, ржавые потёки от креплений
    rail, low = ground - top + 5, ground - SLAB - 4
    spots = [x for x in range(x0 + 6, x1 - 6)]
    for x in spots:
        darken(x, rail, 0.74)
        darken(x, rail + 1, 0.86)
        darken(x, low - 1, 0.9)
    middle = (x0 + x1) // 2
    for joint in (middle - rnd.randint(28, 52), middle + rnd.randint(28, 52)):
        for y in range(rail + 2, low):
            darken(joint, y, 0.84)
    for side in (x0 + 6, middle + 3, x1 - 9):
        if rnd.random() < 0.75:
            length = rnd.randint(12, 34)
            for y in range(rail + 2, min(low, rail + 2 + length)):
                part = (y - rail) / length
                darken(side + (1 if (y // 7) % 3 == 1 else 0), y, 0.82 + 0.16 * part)
                if part < 0.5:
                    darken(side + 1, y, 0.9)


def balcony_door():
    """Балконная дверь снаружи: сверху фрамуга, ниже стекло, внизу глухая филёнка. Верх вровень с окном рядом."""
    w, h = 68, 148
    c, glow = Canvas(w, h), Canvas(w, h)
    c.framed(0, 0, w - 1, h - 1, WHITE_MID, WHITE_EDGE)
    c.framed(0, 0, w - 1, 5, WHITE, WHITE_EDGE)
    c.rect(1, 1, w - 2, 2, WHITE_HI)
    c.rect(4, 6, w - 5, 6, WHITE_LINE)
    c.rect(4, 37, w - 5, 37, WHITE_HI)
    glass = lambda k, a: solids.color(k)[:3] + (a,)
    panes = (8, 10, w - 9, 33), (12, 45, w - 13, 96)
    # Полотно двери
    c.framed(6, 39, w - 7, h - 4, WHITE_MID, WHITE_LINE)
    c.rect(7, 40, w - 8, 30, WHITE_HI)
    for left, top, right, bottom in panes:
        draw.sash(c, left - 3, top - 3, right + 3, bottom + 3, glass("2c363c", 0x78), glass("8b999f", 0x80), glass("1f272b", 0xA8))
    c.framed(13, 105, w - 14, h - 11, WHITE_LOW, WHITE_LINE)
    c.framed(16, 108, w - 17, h - 14, WHITE_MID, WHITE_LINE)
    c.rect(17, 109, w - 18, 97, WHITE_HI)
    c.rect(1, h - 3, w - 2, h - 2, "6f737e")
    for x in range(w):
        for y in range(h):
            if 0 < c.im.getpixel((x, y))[3] < 255:
                glow.dot(x, y, "ebebeb")
    c.has_top = True
    c.save("balcony_door")
    glow.save("balcony_door_glow", flat="свечение")


OUT_WALL = "Assets/Sprites/Generated/Yard"


def box_of_things(x, w, tall, base):
    return lambda s, near, far: s.add(box(x, x + w, SLAB, SLAB + tall, near + 8, far - 6), tones(base), 0)


def skis(back):
    """Лыжи прислонены к стене: загнутые носки, крепления и одна палка. Низ стоит на плите."""
    def put(x0, y0, x1, y1, tone):
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                back.putpixel((x, y), solids.color(tone))
    low = 93
    # Палка
    put(111, 14, 111, low, "a08a5c")
    put(112, 14, 112, low, "4a3c26")
    put(110, 13, 112, 19, "2a2c2e")
    put(109, 85, 114, 86, "2a2c2e")
    for x, lift in ((98, 1), (104, 3)):
        put(x, lift + 4, x + 4, low, "341816")
        put(x + 1, lift + 1, x + 3, lift + 4, "341816")
        put(x + 1, lift + 4, x + 1, low - 1, "9a4a40")
        put(x + 2, lift + 2, x + 3, low - 1, "7d3a34")
        put(x + 3, lift + 2, x + 3, lift + 3, "341816")
        put(x + 1, lift + 7, x + 3, lift + 9, "c9b78f")
        # Крепление: дужка и площадка под ботинок
        put(x, lift + 46, x + 4, lift + 54, "2a2c2e")
        put(x + 1, lift + 47, x + 3, lift + 48, "8e9396")


def laundry(s, near, far):
    d = near + 6
    for x, w, tall, k in ((28, 22, 34, "a8a196"), (54, 16, 26, "6d7c88"), (112, 24, 30, "8d6a58")):
        s.add(box(x, x + w, SLAB + RAIL + 22 - tall, SLAB + RAIL + 22, d, d + 1.2), tones(k), 0.1, lambda a, h, q, n, x=x: -0.8 * (np.mod(np.floor(a - x), 8) == 5))
    s.add(box(14, BALCONY_W - 14, SLAB + RAIL + 22, SLAB + RAIL + 23, d, d + 1), ("8a8178",) * 6, 0, seam=False)
    for x in (14, BALCONY_W - 14):
        s.add(box(x - 1, x + 1, SLAB, SLAB + RAIL + 24, d, d + 2), IRON_TONES, 0)


# Вещи стоят в простенке посередине: ни левая, ни правая дверь туда не доходит
def balconies():
    balcony_door()
    balcony("balcony_bars", 1, things=(box_of_things(81, 30, 30, "7d5a34"),))
    balcony("balcony_blue", 2, "566f80", hung=(laundry,))
    balcony("balcony_slate", 3, "8a8983", corrugated=True, painted=skis)
    balcony("balcony_green", 4, "5d7154")
    balcony("balcony_glazed", 5, "7d6a4c", is_glazed=True)
    # Лоджии новых домов: белый пластик, глухой низ под цвет отделки
    for seed, (name, panel, sashes) in enumerate((("white", "b1afa8", 4), ("grey", "85888a", 3), ("sand", "a3947a", 4), ("brick", "8a5d4b", 3)), 6):
        balcony(f"loggia_{name}", seed, panel, is_glazed=True, window="b9b8b3", sashes=sashes, is_new=True)
    # У каждой квартиры своё остекление: белый пластик, старое дерево или ничего
    for seed, (name, panel) in enumerate((("white", "b1afa8"), ("sand", "a3947a"), ("brick", "8a5d4b"), ("blue", "7f8e99")), 20):
        balcony(f"loggia_{name}_open", seed, panel, is_new=True)
        balcony(f"loggia_{name}_wood", seed + 10, panel, is_glazed=True, window="6b5443", sashes=6, is_new=True)
    # Обшиты сами жильцы: белый сайдинг и коричневая вагонка
    balcony("loggia_siding", 41, "b9b8b3", has_siding=True, is_glazed=True, window="c2c1bc", sashes=3, is_new=True)
    balcony("loggia_lining", 42, "7a5a41", has_siding=True, is_glazed=True, window="6b5443", sashes=5, is_new=True)
    balcony("loggia_blue", 40, "7f8e99", is_glazed=True, window="b9b8b3", sashes=4, is_new=True)


if __name__ == "__main__":
    draw.OUT = OUT_WALL
    everything = {"sedan": lambda: car("sedan"), "hatch": lambda: car("hatch"), "swing": swing, "slide": slide, "sandbox": sandbox, "arch": climbing_arch, "rack": carpet_rack, "balconies": balconies}
    for name in sys.argv[1:] or everything:
        everything[name]()

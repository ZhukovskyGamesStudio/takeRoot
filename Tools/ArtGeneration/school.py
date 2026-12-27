"""Школа и детский сад: парты, доска, раздевалка, столовая, спортзал, группы, навес, ворота, турник, ограда, вывески.

Запуск из корня: python Tools/ArtGeneration/school.py [что рисовать]. 1 px = 1,56 см, всё из тел, см. solids.py."""
import os
import random
import sys
import numpy as np
from PIL import Image
import draw
from courtyard import BLUE_IRON, GREEN_IRON, RED_IRON, YELLOW_IRON, drum, finish, picker, rod, rounded_box, tones, worn
from draw import SHADOW, Canvas
from shop import fill, painted
from solids import Scene, box, color, post
from street import hexed, text_mask
from yard import CELL, ground_shadow, shade

OUT = "Assets/Sprites/Generated/School"
DESK, DESK_METAL, PLY = tones("93815f"), tones("5b6a5e"), tones("8a6a48")
WHITE = tones("b3aea3")


def floor_shadow(size, *areas):
    """Сплошная тень на полу под мебелью: x0, y0, x1, y1 в пикселях рисунка."""
    im = Image.new("RGBA", size)
    for x0, y0, x1, y1 in areas:
        im.paste((0, 0, 0, 65), (x0, y0 + 1, x1 + 1, y1))
        im.paste((0, 0, 0, 65), (x0 + 1, y0, x1, y1 + 1))
    return im


# ---------- Класс ----------

def chair(s, x, d, wide, deep, seat, back, wood, metal, faces_us=False):
    """Стул на четырёх железных ножках. Спинка — у ближнего края, если на нём сидят спиной к нам."""
    leg = 2.5
    behind = d + deep - 3 if faces_us else d
    for a in (x, x + wide - leg):
        for b in (d, d + deep - leg):
            s.add(box(a, a + leg, 0, seat, b, b + leg), metal, 0)
        s.add(box(a, a + leg, seat, back - 3, behind, behind + 2), metal, 0)
    s.add(box(x - 1, x + wide + 1, seat, seat + 2, d + (0 if faces_us else 2), d + deep), wood, 0.2)
    s.add(box(x - 1, x + wide + 1, back - 10, back, behind - 1, behind + 1), wood, 0.1)


def school_desk():
    """Двухместная парта 120 × 50 см и два стула. Ученики сидят спиной к нам, лицом к доске."""
    w, h, ground = 3 * CELL, 100, 95
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, near, far, tall = 9, 87, 22, 54, 46
    for x in (x0 + 3, x1 - 6):
        s.add(box(x, x + 3, 0, tall - 2, near + 14, near + 17), DESK_METAL, 0)
        s.add(box(x, x + 3, 0, 3, near + 2, far - 2), DESK_METAL, 0)
    s.add(box(x0 + 6, x1 - 6, 24, tall - 2, far - 4, far - 2), DESK, -0.5)
    s.add(box(x0, x1, tall - 2, tall + 1, near, far), DESK, 0.1)
    for x in (17, 55):
        chair(s, x, 4, 24, 22, 28, 53, PLY, DESK_METAL)
    # Раскрытая тетрадь и учебник: на парте кто-то занимался
    s.add(box(18, 34, tall + 1, tall + 1.6, near + 12, near + 24), WHITE, 0.2, picker(lambda x, y, d, n: [(np.floor(x) == 26, "8f8a80")]))
    s.add(box(64, 76, tall + 1, tall + 3.5, near + 8, near + 21), tones("4d6a86"), 0)
    finish(c, s, "school_desk", back=70, skirt=8, under=floor_shadow((w, h), (12, 48, 87, 76), (17, 74, 43, 92), (55, 74, 81, 92)))


def board():
    """Меловая доска из трёх створок, 3 × 1 м: рама, лоток для мела, запись урока."""
    w, h = 6 * CELL, 76
    c, k = Canvas(w, h), tones("4c6a57")
    frame = tones("8c7450")
    for x0, x1 in ((1, 46), (145, 190)):
        c.framed(x0, 4, x1, 66, frame[3], frame[0])
        c.rect(x0 + 1, 5, x1 - 1, 6, frame[5])
        c.framed(x0 + 3, 9, x1 - 3, 63, k[3], k[0])
        c.rect(x0 + 4, 10, x1 - 4, 11, k[2])
    c.framed(45, 1, 146, 68, frame[3], frame[0])
    c.rect(46, 2, 145, 3, frame[5])
    c.framed(48, 6, 143, 64, k[3], k[0])
    c.rect(49, 7, 142, 8, k[2])
    # Разводы от тряпки
    for x0, x1, y in ((58, 84, 52), (62, 92, 55), (104, 128, 47), (152, 176, 40), (12, 30, 46)):
        c.rect(x0, y, x1, y + 1, k[4])
    chalk = "b9c0b2"
    for text, x, y in (("УРОК", 56, 14), ("7+5=12", 56, 27), ("9-4=5", 104, 27)):
        for a, b in mask(text):
            c.dot(x + a, y + b, chalk)
    # Лоток выступает на 8 см: сверху видна полочка, на ней мел и тряпка
    c.framed(52, 66, 139, 72, frame[3], frame[0])
    c.rect(53, 67, 138, 70, frame[5])
    c.rect(62, 68, 66, 68, "d6d2c6")
    c.rect(70, 69, 73, 69, "d6d2c6")
    c.framed(112, 65, 123, 69, "9a8f86", "5d554f")
    c.rect(54, 73, 137, 75, SHADOW)
    c.rect(5, 67, 44, 69, SHADOW)
    c.rect(149, 67, 188, 69, SHADOW)
    c.has_top = True
    c.save("school_board")


DIGITS = {
    "7": "111 001 010 010 010", "5": "111 100 111 001 111", "1": "010 110 010 010 111", "2": "111 001 111 100 111", "9": "111 101 111 001 111", "4": "101 101 111 001 001",
    "+": "000 010 111 010 000", "-": "000 000 111 000 000", "=": "000 111 000 111 000", "У": "101 101 111 001 110", "Р": "111 101 111 100 100", "О": "111 101 101 101 111", "К": "101 101 110 101 101"}


def mask(text):
    return [(i * 5 + a, b) for i, k in enumerate(text) for b, r in enumerate(DIGITS[k].split()) for a, v in enumerate(r) if v == "1"]


def coat_rack():
    """Напольная вешалка раздевалки 2 × 0,45 м: рама из труб, крючки, на них куртки и мешок со сменкой."""
    w, h, ground = 4 * CELL, 142, 136
    c, s = Canvas(w, h), Scene(w, h, ground)
    top, middle = 108, 14
    for x in (6, 119):
        s.add(rod((x, 2, 1), (x, 2, 28), 2), DESK_METAL, 0)
        s.add(rod((x, 0, middle), (x, top, middle), 2.2), DESK_METAL, 0)
    s.add(rod((4, top, middle), (121, top, middle), 2.4), DESK_METAL, 0.3)
    s.add(box(7, 118, 12, 15, middle - 6, middle + 6), PLY, 0.2)
    for x in (9, 112):
        s.add(box(x, x + 4, 8, 12, middle - 5, middle + 5), DESK_METAL, 0)
    for x in range(15, 112, 12):
        s.add(box(x, x + 2, top - 6, top - 1, middle - 4, middle - 2), tones("77797a"), 0.4, casts=False)
    for x, wide, long, base, has_hood, tilt in ((16, 24, 58, "4d5f78", True, 0), (41, 22, 48, "7a4239", False, 0), (88, 24, 62, "55614a", True, 0.2)):
        coat(s, x, wide, long, tones(base), top - 2, middle - 4, has_hood, tilt)
    bag(s, 76, top - 4, middle - 4)
    finish(c, s, "coat_rack", back=45, skirt=8, under=floor_shadow((w, h), (8, 116, 118, 131), (12, 131, 113, 133)))


def bag(s, cx, top, d):
    """Мешок со сменкой на двух верёвочках: горло собрано складками, сбоку выпирает ботинок."""
    k, neck = tones("a0894f"), top - 7
    for side in (-1, 1):
        s.add(rod((cx, top, d), (cx + side * 3, neck, d), 0.8), k, -0.8, seam=False, casts=False)

    def body(px, y, z):
        down = neck - y
        left = np.interp(down, (0, 3, 8, 20, 27), (4, 3, 6, 7.5, 5))
        right = np.interp(down, (0, 3, 8, 15, 19, 27), (4, 3, 6, 7, 9.5, 6))
        return np.maximum.reduce([cx - left - px, px - cx - right, y - neck, neck - 27 - y, d - 6 - z, z - d])
    s.add(body, k, 0, picker(lambda px, y, z, n: [((neck - y < 6) & (np.floor(px) % 3 == 0), k[1]), ((np.abs(neck - y - 3) < 0.6), k[1]), ((px > cx + 3) & (np.abs(neck - y - 15 - (cx + 8 - px) * 0.4) < 0.6), k[2])]))


def coat(s, x, wide, long, k, top, d, has_hood, tilt):
    """Куртка на крючке: капюшон или ворот с петлёй, рукава вдоль боков, молния и карманы. tilt — висит криво."""
    cx = x + wide / 2
    if not has_hood:
        s.add(rod((cx, top - 1, d - 3), (cx, top - 7, d - 3), 0.9), k, -0.6, seam=False)
        top -= 5
    low = top - long

    def body(px, y, z):
        y = y + tilt * (px - cx)
        shoulders = 3 + (top - y) * 0.9 if has_hood else np.where(top - y < 4, 5, 6 + (top - y - 4) * 1.3)
        half = np.minimum(wide / 2 - 4 + (top - y) / long * 2, shoulders)
        return np.maximum.reduce([np.abs(px - cx) - half, y - top, low - y, d - 6 - z, z - d])

    def marks(px, y, z, n):
        a, b = np.floor(px), top - y - tilt * (px - cx)
        pocket = (np.abs(b - long * 0.68) < 0.6) & (np.abs(np.abs(px - cx) - 4) < 2.2)
        collar = (b < 7) & (b > 5) & (np.abs(px - cx) < 5) if has_hood else (b < 5) & (b > 3.4)
        return [((a == np.floor(cx)) & (b > (7 if has_hood else 4)), k[1]), (pocket, k[1]), (top - y > long - 3, k[2]), (collar, k[1])]
    s.add(body, k, 0, picker(marks))
    for side in (-1, 1):
        # У криво висящей правый рукав заправлен за полу
        is_tucked = tilt and side > 0
        shoulder = top - 9 - tilt * side * (wide / 2 - 6)
        sleeve = None if side < 0 else picker(lambda px, y, z, n: [(y < top + 9, k[2])])
        s.add(rod((cx + side * (wide / 2 - 6), shoulder, d - 5 + 5 * is_tucked), (cx + side * (wide / 2 - (4 if is_tucked else 1)), shoulder + 9 - long * (0.6 if is_tucked else 0.74), d - 6 + 6 * is_tucked), 3), k, 0.2, sleeve)


# ---------- Столовая и спортзал ----------

def canteen_table():
    """Стол столовой 190 × 70 см, с двух сторон лавки."""
    w, h, ground = 4 * CELL, 126, 121
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, top = 3, 125, tones("9b9a8c")
    for near in (0, 86):
        for x in (x0 + 10, x1 - 13):
            s.add(box(x, x + 3, 0, 26, near + 3, near + 6), DESK_METAL, 0)
            s.add(box(x, x + 3, 0, 26, near + 12, near + 15), DESK_METAL, 0)
        s.add(box(x0 + 4, x1 - 4, 26, 29, near, near + 18), PLY, 0.2)
    for x in (x0 + 8, x1 - 11):
        s.add(box(x, x + 3, 0, 45, 30, 33), DESK_METAL, 0)
        s.add(box(x, x + 3, 0, 45, 62, 65), DESK_METAL, 0)
    s.add(box(x0 + 6, x1 - 6, 40, 45, 28, 30), DESK_METAL, 0)
    s.add(box(x0, x1, 45, 48, 22, 68), top, 0.2)
    # Солонка и стаканы стоят посередине, поднос с тарелкой забыли
    s.add(box(28, 54, 48, 49.5, 34, 52), tones("7a5a44"), 0.2)
    s.add(drum(41, 43, 8.5, 49.5, 51), WHITE, 0.4)
    finish(c, s, "canteen_table", back=105, skirt=8, under=floor_shadow((w, h), (6, 58, 122, 78), (9, 103, 119, 120)))
    # Дно тарелки темнее борта, у стаканов виден край и пустота внутри
    im = c.im
    cy = ground - 51 - 0.87 * 43
    for x in range(w):
        for y in range(h):
            if ((x + 0.5 - 41) / 5.5) ** 2 + ((y + 0.5 - cy) / 2.6) ** 2 <= 1:
                im.putpixel((x, y), color(WHITE[2] if y + 0.5 < cy - 1 else WHITE[3]))
    glass = {"#": "454f54", "o": "c3cfd2", "x": "5b6a70", "l": "a5b5ba", "m": "8c9da3", "r": "74858b", ".": None}
    rows = "..###..", ".#ooo#.", "#oxxxo#", "#oxxxo#", "#mooom#", "#lmmmr#", "#lmmmr#", "#lmmmr#", "#lmmmr#", "#lmmmr#", "#lmmmr#", ".#####."
    for left, top_ in ((70, 18), (82, 23)):
        for y, row in enumerate(rows):
            for x, key in enumerate(row):
                if glass[key]:
                    im.putpixel((left + x, top_ + y), color(glass[key]))
        for x in range(2, 9):
            im.putpixel((left + x, top_ + len(rows)), color(top[2]))
    c.save("canteen_table")


def wall_bars():
    """Шведская стенка 1 × 2,4 м, вынос от стены 12 см."""
    w, h, ground = 2 * CELL, 166, 162
    c, s = Canvas(w, h), Scene(w, h, ground)
    wood = tones("9a7a4e")
    for x in (2, 58):
        s.add(box(x, x + 4, 0, 152, 0, 8), wood, 0)
    for i in range(12):
        y = 9 + i * 12
        s.add(rod((5, y, 3), (59, y, 3), 1.8), wood, 0.3, casts=i % 2 == 0)
    finish(c, s, "wall_bars", back=16, skirt=6)


def basketball_hoop():
    """Щит 120 × 75 см на кронштейнах, кольцо вынесено на 40 см: видно эллипсом, под ним сетка."""
    w, h = 3 * CELL, 88
    c, k = Canvas(w, h), tones("b3aea3")
    x0, x1, y1 = 9, 86, 55
    c.rect(x0 + 4, y1 + 1, x1 + 3, y1 + 5, SHADOW)
    c.box(x0, 1, x1, 8, y1 - 7, (k[5], k[4], k[3]), k[0])
    red = tones("8f4336")
    for a, b, d, e in ((x0 + 2, 9, x1 - 2, y1 - 2), (33, 25, 62, 46)):
        for t in range(2):
            c.path([(a + t, b + t), (d - t, b + t), (d - t, e - t), (a + t, e - t), (a + t, b + t)], red[3])
    # Кольцо 45 см: дальний край у щита, ближний ближе к нам, то есть ниже
    cx, cy, rx, ry = 47.5, 58, 14.5, 7
    net = "c3beb2"
    c.framed(43, 42, 52, 51, red[2], red[0])
    inside = lambda x, y, g: draw.is_in_ellipse(x, y, cx, cy, rx - g, ry - g * 0.8)
    strands = 6
    for back in (True, False):
        for i in range(strands):
            for lean in (-1, 1):
                points = []
                for t in range(0, 27):
                    a = np.pi * 2 * (i + lean * t / 14) / strands
                    if (np.sin(a) < 0) != back:
                        points.append(None)
                        continue
                    r = 1 - 0.42 * (t / 26) ** 0.7
                    points.append((round(cx - 0.5 + np.cos(a) * (rx - 1) * r), round(cy + 1 + np.sin(a) * (ry - 1) * r + t)))
                for p in points:
                    if p and p[1] < h:
                        c.dot(*p, "8f8b82" if back else net)
        for y in range(h):
            for x in range(w):
                if inside(x, y, 0) and not inside(x, y, 2.2) and (y + 0.5 < cy) == back:
                    c.dot(x, y, red[4] if not back else red[2])
                elif (y + 0.5 < cy) == back and not inside(x, y, 0) and any(inside(x + a, y + b, 0) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))) and not back:
                    c.dot(x, y, red[0])
    c.has_top = True
    c.save("basketball_hoop")


def gym_bench():
    """Гимнастическая скамейка 1,9 м × 24 см, высотой 30 см."""
    w, h, ground = 4 * CELL, 46, 41
    c, s = Canvas(w, h), Scene(w, h, ground)
    wood = tones("9a7a4e")
    for x in (14, 104):
        s.add(box(x, x + 9, 0, 16, 2, 14), wood, -0.4)
    s.add(box(10, 118, 5, 9, 6, 9), wood, -0.5)
    s.add(box(3, 125, 16, 20, 0, 16), wood, 0.2, picker(lambda x, y, d, n: [((n[1] > 0.6) & (np.floor(d * 0.87) == 7), wood[3])]))
    finish(c, s, "gym_bench", back=30, skirt=8)


# ---------- Группа детского сада ----------

def kids_table():
    """Детский стол 110 × 60 см высотой 50 см, четыре стульчика, на столе рисуют."""
    w, h, ground = 3 * CELL, 112, 107
    c, s = Canvas(w, h), Scene(w, h, ground)
    metal, near, far, tall = tones("7d7a72"), 20, 60, 31
    seats = (tones("a0632f"), tones("4f7352")), (tones("4d6a86"), tones("a8883f"))
    for x, k in zip((18, 58), seats[1]):
        chair(s, x, 62, 20, 16, 18, 38, k, metal, True)
    for x in (13, 80):
        for d in (near + 2, far - 5):
            s.add(box(x, x + 3, 0, tall, d, d + 3), metal, 0)
    s.add(box(9, 87, tall, tall + 3, near, far), tones("a08a5e"), 0.2)
    for x, k in zip((18, 58), seats[0]):
        chair(s, x, 2, 20, 16, 18, 38, k, metal)

    def sketch(x, y, d, n):
        a, b = np.floor(x), np.floor(d * 0.87)
        house = (np.abs(a - 29) < 4) & (b > 27) & (b < 32)
        roof = (np.abs(a - 29) < 32 + 5 - b) & (b >= 32) & (b < 36)
        return [(house, "a0632f"), (roof, "8f4336"), ((np.abs(a - 37) < 1.5) & (np.abs(b - 35) < 1.5), "a8883f")]
    s.add(box(22, 42, tall + 3, tall + 3.6, 28, 46), WHITE, 0.2, picker(sketch))
    s.add(drum(49, 47, 4, tall + 3, tall + 12), tones("4d6a86"), 0)
    for x, lean, tone in ((47, -2, "a0632f"), (49, 0, "4f7352"), (51, 2, "8f4336")):
        s.add(rod((x, tall + 9, 47), (x + lean, tall + 19, 47), 1), tones(tone), 0.4, casts=False)
    finish(c, s, "kids_table", back=90, skirt=8, under=floor_shadow((w, h), (12, 60, 84, 90), (18, 90, 39, 105), (58, 90, 79, 105)))


def kids_cots():
    """Две детские кроватки 60 × 140 см, стоят парой, изголовьем от нас."""
    w, h, ground = 3 * CELL, 126, 121
    c, s = Canvas(w, h), Scene(w, h, ground)
    wood, deep = tones("9b8058"), 90
    for x, base, band in ((3, "56718a", "7f94a3"), (51, "8a5f55", "ab897c")):
        k, stripe = tones(base), tones(band)
        x1 = x + 42
        s.add(box(x, x1, 0, 40, deep - 3, deep), wood, 0)
        for a in (x, x1 - 3):
            s.add(box(a, a + 3, 8, 18, 2, deep - 2), wood, 0)
        s.add(box(x + 3, x1 - 3, 8, 23, 3, deep - 3), WHITE, 0)
        s.add(rounded_box(x + 7, x1 - 7, 23, 28, deep - 26, deep - 7, 4), WHITE, 0.6)

        def folds(a, y, d, n, x=x, k=k, stripe=stripe):
            top = n[1] > 0.6
            return [(top & (d > 58), WHITE[4]), (top & (np.floor(d * 0.87) == 50), WHITE[1]),
                    (top & (d < 57) & (np.floor(a - x) % 12 >= 9), stripe[4]), (~top & (np.floor(a - x) % 12 >= 9), stripe[2])]
        s.add(rounded_box(x + 2.5, x1 - 2.5, 14, 26, 3, 64, 3), k, 0, picker(folds))
        s.add(box(x, x1, 0, 27, 0, 3), wood, 0, picker(lambda a, y, d, n, x=x, x1=x1: [((n[2] < -0.6) & (y > 9) & (y < 21) & (a > x + 6) & (a < x1 - 6) & ((y < 10) | (y > 20) | (a < x + 7) | (a > x1 - 7)), wood[1])]))
    finish(c, s, "kids_cots", back=100, skirt=8)


BADGES = {
    "apple": ("..1..", ".000.", "00000", "00000", ".000."), "house": ("..0..", ".000.", "00000", ".111.", ".111."), "ball": (".000.", "00111", "00000", "11100", ".000."),
    "fir": ("..0..", ".000.", "..0..", ".000.", "00000"), "boat": ("..0..", ".00..", "000..", "11111", ".111.")}


def lockers(name, colors, badges):
    """Шкафчики раздевалки: пять дверец, у каждого ребёнка своя картинка. Снизу лавочка."""
    w, h, ground = 3 * CELL, 126, 121
    c, s, cells = Canvas(w, h), Scene(w, h, ground), {}
    x0, tall = 1, 90
    for i, (base, badge) in enumerate(zip(colors, badges)):
        k = [hexed(t) for t in tones(base)]
        a, b = x0 + 2 + i * 18, x0 + 18 + i * 18
        fill(cells, a, b, 22, 86, k[0])
        fill(cells, a + 1, b - 1, 23, 85, k[3])
        fill(cells, a + 1, b - 1, 85, 85, k[5])
        fill(cells, a + 1, a + 1, 23, 84, k[4])
        fill(cells, b - 1, b - 1, 23, 84, k[2])
        fill(cells, a + 5, a + 11, 66, 74, "c4bba6")
        for y, r in enumerate(BADGES[badge]):
            for x, v in enumerate(r):
                if v != ".":
                    cells[a + 6 + x, 72 - y] = ("8f4336", "4f7352")[int(v)] if badge not in ("fir", "boat") else ("4f7352", "4d6a86")[badge == "boat"] if v == "0" else "8f4336"
        fill(cells, b - 4, b - 3, 49, 53, "3b3835")
        for y in (32, 35):
            fill(cells, a + 5, a + 11, y, y, k[1])
    s.add(box(x0, 95, 0, tall, 14, 36), tones("a49a84"), 0, painted(cells))
    # Лавочка для переобувания
    for x in (5, 88):
        s.add(box(x, x + 3, 0, 16, 2, 5), PLY, 0)
    s.add(box(x0, 95, 16, 19, 0, 14), PLY, 0.3)
    finish(c, s, f"kids_lockers_{name}", back=50, skirt=8)


def toy_shelf():
    """Открытый стеллаж для игрушек 1,5 × 0,35 м, высотой 85 см: кубики, пирамидка, мяч, машинка, книжки, мишка."""
    w, h, ground = 3 * CELL, 90, 85
    c, s, cells = Canvas(w, h), Scene(w, h, ground), {}
    x0, x1, tall = 1, 95, 56
    frame = [hexed(t) for t in tones("a08a5e")]
    for a, b in ((4, 31), (34, 61), (64, 91)):
        for low in (5, 31):
            fill(cells, a, b, low, low + 21, "3f382f")
            fill(cells, a, b, low, low + 5, frame[2])
            fill(cells, a, b, low + 19, low + 21, "2f2a24")
    red, blue, green, yellow = "8f4336", "4d6a86", "4f7352", "a8883f"

    def cube(x, y, base, size=8):
        k = [hexed(t) for t in tones(base)]
        fill(cells, x, x + size - 1, y, y + size - 1, k[1])
        fill(cells, x, x + size - 2, y + 1, y + size - 1, k[3])
        fill(cells, x, x + size - 2, y + size - 2, y + size - 1, k[5])

    def disc(cx, cy, r, base):
        k = [hexed(t) for t in tones(base)]
        for x in range(int(cx - r) - 1, int(cx + r) + 2):
            for y in range(int(cy - r) - 1, int(cy + r) + 2):
                far = np.hypot(x + 0.5 - cx, y + 0.5 - cy)
                if far <= r:
                    cells[x, y] = k[1] if far > r - 1 else k[4] if x + 0.5 - cx < 0 and y + 0.5 - cy > 0 else k[3]
    # Верхний ряд: мяч, книжки, пирамидка
    disc(17, 41, 7, red)
    for y in (40, 41):
        fill(cells, 11, 22, y, y, "c4bba6")
    x = 37
    for wide, tall_, base in ((4, 15, blue), (3, 13, red), (4, 16, green), (3, 14, yellow), (4, 15, blue)):
        k = [hexed(t) for t in tones(base)]
        fill(cells, x, x + wide - 1, 34, 33 + tall_, k[3])
        fill(cells, x + wide - 1, x + wide - 1, 34, 33 + tall_, k[1])
        fill(cells, x, x + wide - 2, 45, 45, "c4bba6")
        x += wide
    for i, (half, base) in enumerate(((8, red), (7, yellow), (5, green), (4, blue))):
        k = [hexed(t) for t in tones(base)]
        fill(cells, 78 - half, 77 + half, 34 + i * 4, 37 + i * 4, k[3])
        fill(cells, 78 - half, 77 + half, 34 + i * 4, 34 + i * 4, k[1])
        fill(cells, 78 - half + 1, 77 + half - 2, 37 + i * 4, 37 + i * 4, k[5])
    # Нижний ряд: кубики, грузовик, мишка
    for x, y, base in ((6, 8, blue), (15, 8, yellow), (11, 16, green)):
        cube(x, y, base)
    k = [hexed(t) for t in tones(green)]
    fill(cells, 37, 50, 12, 19, k[3]), fill(cells, 37, 50, 19, 19, k[5]), fill(cells, 37, 58, 11, 11, k[1])
    y_ = [hexed(t) for t in tones(yellow)]
    fill(cells, 51, 58, 12, 21, y_[3]), fill(cells, 54, 57, 16, 19, "8c9da3"), fill(cells, 51, 58, 21, 21, y_[5])
    disc(42, 11, 3, "4a4745"), disc(54, 11, 3, "4a4745")
    disc(78, 13, 6, "8a6440"), disc(78, 21, 4.6, "8a6440"), disc(74, 25, 2, "8a6440"), disc(82, 25, 2, "8a6440"), disc(71, 13, 2.4, "8a6440"), disc(85, 13, 2.4, "8a6440")
    cells[76, 21] = cells[79, 21] = "2b2320"
    fill(cells, 77, 78, 19, 19, "2b2320")
    s.add(box(x0, x1, 0, tall, 0, 22), tones("a08a5e"), 0, painted(cells))
    finish(c, s, "toy_shelf", back=40, skirt=8)


# ---------- Двор ----------

def shade_pavilion():
    """Теневой навес группы 5 × 1,9 м: односкатная крыша, глухая дощатая стенка сзади, лавка вдоль неё, спереди открыто."""
    w, h, ground = 10 * CELL, 264, 258
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, low = 8, 312, 120, 136
    roof, wall, floor = tones("7a7f80"), tones("5f7a86"), tones("837767")
    red = tones("8f5b3c")
    # Край тени: у левого торца солнце заходит под крышу глубже
    shade_from = lambda x: 60.5 + 15 * (x < x0 + 24) + 7 * ((x >= x0 + 24) & (x < x0 + 36))
    boards = lambda x, y, d, n: [((n[2] < -0.6) & (np.floor(x) % 16 == 3), wall[1]), ((n[2] < -0.6) & (np.floor(x) % 16 == 4), wall[4])]
    planks = lambda x, y, d, n: [((n[1] > 0.6) & (np.floor(d * 0.87) % 13 == 6), floor[2]),
                             # Под крышей тень, у стоек она ложится уступами
                             ((n[1] > 0.6) & (d > shade_from(x)) & (np.floor(d * 0.87) % 13 != 6), "837767"),
                             ((n[1] > 0.6) & (d > shade_from(x)) & (np.floor(d * 0.87) % 13 == 6), "6b6154"),
                             *[((n[1] > 0.6) & (d > 102) & (x > 26) & (x < 294), "6b6154")], *[((n[1] > 0.6) & (x > a + 6) & (x < a + 13) & (d < 7) & (d > 3.4), "837767") for a in (x0 + 2, 106, 208)]]
    s.add(box(x0, x1, 0, 6, 0, deep), floor, 0, picker(planks))
    s.add(box(x0 + 4, x1 - 4, 6, low, deep - 5, deep - 2), wall, -0.6, picker(boards))
    # Боковые щиты до половины, сверху просвет
    for x in (x0 + 2, x1 - 6):
        s.add(box(x, x + 4, 6, 64, 50, deep - 5), wall, 0, casts=False)
    for x in (x0 + 2, 106, 208, x1 - 8):
        s.add(box(x, x + 6, 6, low, 3, 9), wall, 0.2, worn(x, x, x + 6, 6, 40, 5), casts=False)
    for x in (40, 156, 272):
        s.add(box(x, x + 5, 6, 21, deep - 26, deep - 22), wall, -0.8, casts=False)
    seam = picker(lambda x, y, d, n: [((n[1] > 0.6) & (np.floor(d * 0.87) == np.floor((deep - 19) * 0.87)), red[1])])
    s.add(box(24, 296, 21, 25, deep - 30, deep - 9), red, -1, seam, casts=False)

    def slope(x, y, d):
        return low + 4 + 14 * (d + 4) / (deep + 6)
    sheet = lambda x, y, d: np.maximum.reduce([2 - x, x - 318, -4 - d, d - deep - 2, y - slope(x, y, d), slope(x, y, d) - 5 - y])
    rnd = random.Random(8)
    joints = np.array([rnd.choice((0, 0, 0, 5, -5, 8)) for _ in range(20)]) + 50
    dark = np.isin(np.arange(20), (4, 11))
    # Ржавеет нижняя кромка листов, вверх по стыкам идут узкие потёки
    edges, streaks = ((92, 114), (233, 242)), ((109, 111, 9), (235, 237, 5))

    def waves(x, y, d, n):
        up, a, b = n[1] > 0.6, np.floor(x), np.floor((d + 4) * 0.87)
        i = np.clip((a - 2) // 18, 0, 19).astype(int)
        joint = b - joints[i]
        return [(up & dark[i] & (joint > 1), shade("7a7f80", 0.93)), (up & (a % 18 == 2), roof[2]), (up & (a % 18 == 3), roof[5]),
                (up & (joint == 0), roof[1]), (up & (joint == 1), roof[5]),
                *[(up & (x > p) & (x < q) & (b < long), "7d6a5a") for p, q, long in streaks],
                *[((n[2] < -0.6) & (x > p) & (x < q) & (y < low + 1.2 + (np.floor(x / 5) % 3 == 1)), "6b4d3b") for p, q in edges]]
    s.add(sheet, roof, 0, picker(waves))
    finish(c, s, "shade_pavilion", back=135, skirt=12)


def goal(is_far):
    """Ворота школьного поля 3 × 2 м из белёных труб, без сетки. Дальние открыты к нам, ближние — от нас."""
    w, h, ground = 6 * CELL + 16, 184, 178
    c, s = Canvas(w, h), Scene(w, h, ground)
    top, deep, x0, x1 = 128, 46, 8, 200
    front, rear = (4, deep) if is_far else (deep, 4)
    white = tones("b9b5ab")
    for x in (x0, x1):
        s.add(rod((x, 0, front), (x, top, front), 3.4), white, 0, worn(x, x - 4, x + 4, 0, 40, 7), merge="post")
        # Упор уходит внутрь, иначе он прячется за стойкой
        foot = x + (14 if x == x0 else -14)
        s.add(rod((x, top - 4, front), (foot, 1, rear), 2), white, -0.4)
        s.add(rod((x, 1, front), (foot, 1, rear), 2), white, -0.4)
    s.add(rod((x0 + 14, 1, rear), (x1 - 14, 1, rear), 2), white, -0.2)
    s.add(rod((x0 - 2, top, front), (x1 + 2, top, front), 3.4), white, 0.2, worn(9, x0, x1, top - 3, top + 3, 5), merge="post")
    y = round(ground - 0.87 * rear)
    feet = round(ground - 0.87 * front)
    finish(c, s, "goal_far" if is_far else "goal_near", back=70, skirt=10, under=floor_shadow((w, h), (x0 + 16, y, x1 - 10, min(h - 1, y + 3)), (x0, feet, x0 + 9, min(h - 1, feet + 3)), (x1 - 2, feet, x1 + 7, min(h - 1, feet + 3))))


def chin_up_bars():
    """Турники в ряд, три высоты: 1,5, 1,8 и 2,1 м."""
    w, h, ground = 6 * CELL + 16, 152, 146
    c, s = Canvas(w, h), Scene(w, h, ground)
    posts, tall = (8, 72, 136, 200), (98, 98, 117, 136)
    bars = 96, 115, 134
    for i, x in enumerate(posts):
        high = max(bars[max(0, i - 1)], bars[min(2, i)]) + 3
        s.add(post(x, 6, 3.2, 0, high), BLUE_IRON, 0, worn(x, x - 4, x + 4, 0, high, 7))
    for i, y in enumerate(bars):
        s.add(rod((posts[i], y, 6), (posts[i + 1], y, 6), 1.8), tones("8b8f91"), 0.2, casts=False)
    finish(c, s, "chin_up_bars", back=20, skirt=12, under=ground_shadow((w, h), *[((posts[i] + posts[i + 1]) // 2 + 6, 141, 28, 4) for i in range(3)]))


def metal_fence():
    """Сварная ограда высотой 1,2 м из прутьев между двумя полосами. Кусками по клетке, как у штакетника, и столб."""
    height, k = 72, tones("55705f")
    names = 6
    whole = Canvas(CELL * names, height + 3)
    w = whole.im.width
    whole.rect(0, height - 1, w - 1, height + 1, SHADOW)
    rnd = random.Random(3)
    for x in range(3, w, 8):
        whole.rect(x, 3, x + 2, height - 6, k[0])
        whole.rect(x, 3, x + 1, height - 6, k[3])
        whole.rect(x, 3, x, height - 6, k[4])
        whole.rect(x, 2, x + 1, 2, k[5])
    for y in (10, height - 12):
        # Полоса 4 см: сверху узкая светлая грань
        whole.rect(0, y, w - 1, y + 5, k[0])
        whole.rect(0, y + 1, w - 1, y + 4, k[3])
        whole.rect(0, y + 1, w - 1, y + 2, k[5])
        whole.rect(0, y + 6, w - 1, y + 6, k[1])
        for x in range(4, w, 8):
            whole.dot(x, y + 4, k[2])
    for _ in range(7):
        x, y = rnd.randrange(3, w - 6), rnd.choice((12, 13, height - 10, height - 9))
        whole.rect(x, y, x + rnd.randint(2, 5), y + 1, "5d4032")
    x = 0
    while x < w:
        size, tall = rnd.randint(4, 8), rnd.randint(4, 8)
        for i in range(size):
            blade = max(1, round(tall * np.sin(np.pi * (i + 0.5) / size)) - (i * 7 + x) % 3)
            whole.rect((x + i) % w, height - blade, (x + i) % w, height, ("5b6f34", "4d6129", "68832e")[(i * 2 + x) % 3])
        x += size + rnd.randint(4, 16)
    for i in range(names):
        part = Canvas(CELL, height + 3)
        part.im.paste(whole.im.crop((i * CELL, 0, (i + 1) * CELL, height + 3)), (0, 0))
        part.has_top = True
        part.save(f"fence_metal_{i}")
    ground = height + 9
    c, s = Canvas(16, height + 12), Scene(16, height + 12, ground)
    s.add(box(3, 11, 0, height - 1, 0, 7), k, 0, worn(4, 3, 11, 0, 60, 4))
    s.add(box(2, 12, height - 1, height + 1, -1, 8), k, 0.4)
    for x, tall in ((1, 4), (2, 6), (4, 2), (10, 4), (12, 6), (13, 3)):
        c.rect(x, ground - tall + 1, x, ground + 1, ("5b6f34", "4d6129", "68832e")[x % 3])
    finish(c, s, "fence_metal_post", back=14, skirt=5)


def sign(name, text, base):
    """Вывеска над входом: короб толщиной 12 см, сверху видна полоса в 7 px."""
    letters, wide = text_mask(text, 2)
    w, h = wide + 28, 35
    c, k = Canvas(w, h), tones(base)
    c.framed(0, 0, w - 1, 31, k[3], k[0])
    c.rect(1, 1, w - 2, 7, k[5])
    c.rect(1, 8, w - 2, 8, k[4])
    c.rect(1, 29, w - 2, 30, k[2])
    c.has_top = True
    for a, b in letters:
        c.dot((w - wide) // 2 + a, 13 + b, "d8d0b8")
    c.rect(2, 32, w - 1, h - 1, SHADOW)
    c.save(name)


if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    everything = {
        "desk": school_desk, "board": board, "rack": coat_rack, "canteen": canteen_table, "bars": wall_bars, "hoop": basketball_hoop, "bench": gym_bench,
        "table": kids_table, "cots": kids_cots, "toys": toy_shelf, "pavilion": shade_pavilion, "goals": lambda: [goal(f) for f in (True, False)], "chinup": chin_up_bars, "fence": metal_fence,
        "lockers": lambda: [lockers("warm", ("a8883f", "9a6a4a", "7f8a5a", "a8883f", "9a6a4a"), ("apple", "house", "fir", "ball", "boat")), lockers("cool", ("5f7f93", "7f8a5a", "8f7f95", "5f7f93", "7f8a5a"), ("fir", "ball", "house", "boat", "apple"))],
        "signs": lambda: [sign("school_sign", "ШКОЛА", "4d5f78"), sign("kindergarten_sign", "ДЕТСКИЙ САД", "7d5b45")]}
    for key in sys.argv[1:] or everything:
        everything[key]()

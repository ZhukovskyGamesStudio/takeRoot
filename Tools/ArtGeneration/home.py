"""Мелкая обстановка: журнальный столик, растения в кадках, коробки, прихожая вдоль боковой стены.

Запуск из корня: python Tools/ArtGeneration/home.py [что рисовать]"""
import math
import random
import sys
import draw
from draw import Canvas, SHADOW, WOOD, WOOD_DARK, WOOD_LINE, WOOD_TOP, is_in_ellipse, solid
from interior import OUT, WOOD_LOW, mug
from wall_items import contact


def coffee_table():
    """Журнальный столик 100 × 50 см, высота 45: столешница, полка под ней, газета, пульт и кружка."""
    w, depth = 64, 28
    front, floor = depth + 5, depth + 5 + 25
    c = Canvas(w, floor + 3)
    c.rect(1, floor - 14, w - 2, floor + 2, SHADOW)
    # Полка видна между ножками
    c.framed(5, front + 9, w - 6, front + 18, WOOD_LOW, WOOD_LINE)
    c.rect(6, front + 15, w - 7, front + 17, WOOD)
    c.rect(6, front + 9, w - 7, front + 10, WOOD_DARK)
    for x in (3, w - 8):
        c.framed(x, front - 1, x + 4, floor, WOOD, WOOD_LINE)
        c.rect(x + 1, front, x + 3, front + 2, WOOD_LOW)
    c.framed(3, front - 1, w - 4, front + 4, WOOD, WOOD_LINE)
    c.rect(4, front, w - 5, front + 1, WOOD_LOW)
    c.framed(0, 0, w - 1, front - 1, WOOD_TOP, WOOD_LINE)
    c.rect(1, front - 4, w - 2, front - 2, WOOD)
    c.has_top = True
    # Газета сложена пополам и лежит чуть наискось
    for y in range(8, 23):
        dx = (22 - y) // 5
        c.rect(8 + dx, y + 1, 28 + dx, y + 1, "6b5b50")
        c.rect(7 + dx, y, 27 + dx, y, "6d675f")
        c.rect(8 + dx, y, 26 + dx, y, "a8a196" if y < 21 else "8a8379")
        if 9 < y < 20 and y % 2 == 0:
            c.rect(10 + dx, y, (24 if y % 4 else 21) + dx, y, "8a8379")
    c.rect(7 + 2, 8, 28 + 2, 8, "6d675f")
    c.rect(7, 22, 27, 22, "6d675f")
    c.rect(11, 11, 19, 12, "5f5a54")
    # Пульт
    c.rect(37, 21, 41, 21, "6b5b50")
    c.framed(36, 10, 40, 20, "343741", "1a1b22")
    for y in (13, 15, 17):
        c.rect(37, y, 39, y, "706e70")
    c.dot(38, 11, "8f4238")
    mug(c, 47, 19)
    c.save("coffee_table")


GREENS = "24381f", "33502a", "456636", "5b7d45"


def leaf(c, x, y, angle, length, width, tones):
    """Лист от черешка (x, y): тёмный край, жилка, верхняя половина светлее."""
    line, low, mid, hi = tones
    ca, sa = math.cos(angle), math.sin(angle)

    def is_in(i, j):
        u, v = (i - x) * ca + (j - y) * sa, -(i - x) * sa + (j - y) * ca
        t = u / length
        return 0 <= t <= 1 and abs(v) <= width / 2 * math.sin(math.pi * min(1, t ** 0.8)) + 0.35

    def tone(i, j):
        v = -(i - x) * sa + (j - y) * ca
        return mid if abs(v) < 0.5 else hi if (v < 0) == (ca >= 0) else low

    solid(c, is_in, line, tone)


def planter(c, cx, floor, width, height, colors):
    """Кадка: сужается книзу, сверху широкий венчик и земля."""
    fill, light, dark, line = colors
    c.rect(cx - width // 2 - 1, floor - 5, cx + width // 2 + 2, floor + 2, SHADOW, 2)
    top = floor - height
    for y in range(top, floor + 1):
        t = (y - top) / height
        half = round(width / 2 - 3 * t)
        dip = max(0, y - floor + 2)
        half -= dip * 2
        for x in range(cx - half, cx + half):
            c.dot(x, y, line if x in (cx - half, cx + half - 1) or y == floor else light if x < cx - half + 4 else dark if x > cx + half - 5 else fill)
    rx = width / 2 + 1
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, top + 2, rx, rx / 2) or abs(x + 0.5 - cx) <= rx and top - 1 <= y <= top + 2, line, lambda x, y: light if x < cx else fill)
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, top - 0.5, rx - 1.5, rx / 2 - 1), line, lambda x, y: "3b2a22" if (x * 7 + y * 5) % 9 else "4d382c")
    c.has_top = True


def ficus():
    """Фикус в кадке, 130 см: два ствола, листья крупные, каждый виден отдельно."""
    c = Canvas(44, 84)
    cx, floor = 21, 80
    planter(c, cx, floor, 22, 17, ("7a4c3c", "8f5d49", "643c30", "3a211b"))
    for points in (((20, 62), (19, 47), (21, 32), (19, 16)), ((23, 62), (26, 48), (27, 36), (30, 24))):
        # Построчно: у наклонной линии из точек между жилкой и контуром остаются дырки
        for (xa, ya), (xb, yb) in zip(points, points[1:]):
            for y in range(yb, ya + 1):
                x = round(xa + (xb - xa) * (y - ya) / (yb - ya))
                c.rect(x - 1, y, x + 1, y, "33241d")
                c.dot(x, y, "6b5242")
    dark, mid, light = GREENS, (GREENS[0], "3d5c31", "4f7140", "66894d"), (GREENS[0], "466a37", "5b7d45", "7a9b58")
    # Сзади тёмные, спереди и сверху светлые
    for x, y, angle, length, width, tones in (
            (20, 40, 200, 17, 9, dark), (27, 44, -10, 15, 9, dark), (20, 52, 160, 15, 8, dark), (26, 56, 30, 14, 8, dark), (20, 28, 235, 17, 9, dark), (30, 34, -55, 17, 9, dark),
            (21, 34, 175, 18, 9, mid), (29, 36, 5, 14, 9, mid), (19, 26, 265, 18, 9, mid), (20, 46, 150, 17, 9, mid), (27, 48, 40, 15, 8, mid),
            (20, 27, 205, 17, 9, light), (30, 32, -30, 13, 8, light), (22, 30, 290, 19, 9, light), (21, 40, 120, 14, 8, light), (28, 40, 75, 14, 8, light), (19, 22, 240, 13, 7, light)):
        leaf(c, x, y - 8, math.radians(angle), length, width, tones)
    c.save("ficus")


def sansevieria():
    """Щучий хвост в светлой кадке, 90 см: жёсткие листья с жёлтой каймой, торчат пучком."""
    c = Canvas(36, 74)
    cx, floor = 17, 70
    planter(c, cx, floor, 22, 16, ("9a918a", "aca39b", "827a74", "4a4340"))
    base = floor - 16
    blades = ((10, 4, 34, 0), (24, 31, 30, 0), (14, 11, 44, 0), (20, 23, 47, 0), (8, 2, 22, 1), (26, 33, 20, 1), (17, 17, 49, 1), (12, 8, 32, 1), (22, 27, 36, 1), (15, 14, 26, 1), (20, 21, 28, 1))
    for x0, x1, height, front in blades:
        tones = ("22331f", "3a5634", "4c6b42", "9a9158") if front else ("22331f", "2f472b", "3d5a36", "7d7849")
        x0 = round(cx + (x0 - cx) * 0.8)
        # Растут из земли: передние начинаются у переднего края кадки, крайние выше
        y0 = base + (round(2.5 * (1 - ((x0 - cx) / 10) ** 2)) if front else -3)
        for i in range(height + 1):
            t = i / height
            x, y = x0 + (x1 - x0) * t * t, y0 - i
            half = 2.6 if t < 0.7 else 2.6 * (1 - t) / 0.3
            a, b = round(x - half), round(x + half)
            c.rect(a - 1, y, b + 1, y, tones[0])
            if b >= a:
                c.rect(a, y, b, y, tones[1] if (i // 3 + x0) % 3 else tones[2])
                if b - a >= 3:
                    c.dot(a, y, tones[3])
                    c.dot(b, y, tones[3])
    c.save("sansevieria")


CARD_TOP, CARD, CARD_LOW, CARD_LINE, TAPE, TAPE_LOW = "a38a6b", "8a7256", "75604a", "46372a", "b8a78a", "9c8b70"


def carton(c, x0, x1, bottom, front, depth, seam):
    """Заклеенная коробка: клапаны сходятся на шве seam, скотч идёт вдоль него и загнут на перед. Углы помяты."""
    top = bottom - front
    c.framed(x0, top - depth, x1, bottom, CARD, CARD_LINE)
    c.rect(x0 + 1, top - depth + 1, x1 - 1, top - 1, CARD_TOP)
    c.rect(x0, top, x1, top, CARD_LINE)
    # Сгиб ловит свет, у пола картон темнее
    c.rect(x0 + 1, top + 1, x1 - 9, top + 1, CARD_TOP)
    c.rect(x0 + 1, bottom - 2, x1 - 1, bottom - 1, CARD_LOW)
    c.rect(seam - 2, top - depth + 1, seam + 2, top - 1, TAPE)
    c.rect(seam, top - depth + 1, seam, top - 1, TAPE_LOW)
    c.rect(seam - 2, top, seam + 2, top, TAPE_LOW)
    for i, end in enumerate((6, 7, 5, 6, 7)):
        c.rect(seam - 2 + i, top + 1, seam - 2 + i, top + end, TAPE)
        c.dot(seam - 2 + i, top + end + 1, CARD_LOW)
    # Смятый ближний угол
    c.px[x1, bottom] = (0, 0, 0, 0)
    c.dot(x1 - 1, bottom - 1, CARD_LINE)
    c.has_top = True


def boxes():
    """Коробки после переезда, 100 × 50 см: две заклеены, на большой стоит открытая с вещами вперемешку."""
    c = Canvas(66, 80)
    floor = 72
    c.rect(1, floor - 14, 36, floor + 2, SHADOW)
    c.rect(37, floor - 12, 64, floor + 6, SHADOW)
    carton(c, 2, 35, floor, 27, 24, 20)
    carton(c, 39, 62, floor + 4, 20, 22, 50)
    c.rect(5, floor - 15, 13, floor - 9, "b3aa9c")
    c.rect(7, floor - 13, 11, floor - 13, "6d675f")
    c.rect(7, floor - 11, 10, floor - 11, "6d675f")
    # Верхняя уже, светлее и сдвинута влево; под ней тень на крышке большой
    top_tone, front, low, line = "b9a081", "a08767", "87704f", "4f3f30"
    x0, x1, y = 7, 26, floor - 31
    c.rect(x0 + 1, y + 1, x1 + 2, y + 1, CARD_LOW)
    c.rect(x0 + 2, y + 2, x1, y + 2, CARD_LOW)
    c.rect(x1 + 1, y - 5, x1 + 2, y, CARD_LOW)
    top = y - 15
    # Дальний клапан откинут назад и виден полосой
    c.framed(x0 + 1, top - 22, x1 - 1, top - 16, top_tone, line)
    c.framed(x0, top - 17, x1, y, front, line)
    c.rect(x0 + 1, y - 1, x1 - 1, y - 1, low)
    c.rect(x0 + 1, top - 16, x1 - 1, top - 1, "3b2e23")
    # Вещи горой: свёрнутый свитер, книга плашмя наискось, край кружки; низ уходит за переднюю стенку
    solid(c, lambda i, j: is_in_ellipse(i, j, 13, top - 5, 6.5, 6.5) and j < top, "3a2321", lambda i, j: "7a4a42" if j < top - 5 else "64392f")
    c.path([(9, top - 7), (12, top - 9), (16, top - 8)], "8f5d53")
    c.path([(9, top - 4), (13, top - 6), (17, top - 5)], "4a2a24")
    for i in range(11):
        # Книга: обложка косым четырёхугольником, снизу обрез
        lift = i // 3
        c.rect(14 + i, top - 11 + lift, 14 + i, top - 3 + lift if top - 3 + lift < top else top - 1, "4a6076")
        c.dot(14 + i, top - 12 + lift, "1f2a36")
        if top - 2 + lift < top:
            c.dot(14 + i, top - 2 + lift, "b5a88e")
    c.rect(14, top - 11, 14, top - 3, "1f2a36")
    c.rect(24, top - 8, 24, top - 1, "1f2a36")
    c.path([(17, top - 8), (21, top - 7)], "8fa0ae")
    # Передний клапан свесился, боковые отогнуты по-разному
    c.rect(x0 + 1, top + 8, x1 - 1, top + 9, low)
    c.framed(x0, top, x1, top + 7, top_tone, line)
    for side, reach, drop in ((-1, 6, 3), (1, 5, 5)):
        edge = x0 if side < 0 else x1
        for k in range(reach + 1):
            x, d = edge + side * k, round(drop * k / reach)
            c.rect(x, top - 17 + d, x, top - 1 + d, top_tone if 0 < k < reach else line)
            c.dot(x, top - 17 + d, line)
            c.dot(x, top - 1 + d, line)
    c.save("boxes")


ALL = coffee_table, ficus, sansevieria, boxes

if __name__ == "__main__":
    draw.OUT = OUT
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()

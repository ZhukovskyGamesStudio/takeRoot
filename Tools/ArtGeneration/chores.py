"""Быт и ремонт: напольные почтовые ящики, двухъярусная кровать, сушилка с бельём, гладильная доска, пылесос, стремянка, матрас.

Запуск из корня: python Tools/ArtGeneration/chores.py [имена]"""
import math
import sys
from PIL import Image
import draw
from draw import BLUE_PLAID, Canvas, SHADOW, WHITE, WHITE_EDGE, WHITE_HI, WHITE_LINE, WHITE_LOW, WHITE_MID, WOOD, WOOD_DARK, WOOD_LINE, WOOD_TOP, is_in_ellipse, solid
from floor import tube, wheel
from interior import OUT
from wall_items import METAL, METAL_HI, METAL_LINE, METAL_LOW

TUBE = METAL_HI, METAL, METAL_LOW, METAL_LINE
# Ткань: свет, цвет, тень, контур
LINEN = "cbc1ba", "bbb0aa", "998e8a", "544946"
BLUE = "6d7480", "59626e", "49515d", "2d323b"
OCHRE = "a8916c", "937c58", "776345", "46372a"
BRICK = "8a5d52", "744a41", "5c3a33", "35211e"
GREEN = "667360", "535f4e", "425043", "2a332c"


def paste_clean(c, path, x, y):
    """Готовый рисунок без его тени."""
    image = Image.open(path).convert("RGBA")
    for j in range(image.height):
        for i in range(image.width):
            if image.getpixel((i, j))[3] == 255:
                c.px[x + i, y + j] = image.getpixel((i, j))


def mailboxes_floor():
    """Почтовые ящики на стойках от пола: 145 × 18 см, низ на 65 см."""
    c = Canvas(98, 108)
    floor, bottom = 103, 60
    c.rect(1, floor - 10, 94, floor + 2, SHADOW)
    # Стойки: квадратная труба 5 см, у пола пластина глубиной 18 см
    for x in (10, 80):
        c.framed(x - 2, floor - 10, x + 5, floor, METAL_LOW, METAL_LINE)
        c.rect(x - 1, floor - 9, x + 4, floor - 3, METAL)
        c.framed(x, bottom - 4, x + 3, floor - 4, METAL_LOW, METAL_LINE)
        c.rect(x + 1, bottom - 4, x + 1, floor - 5, METAL)
        c.rect(x + 1, bottom - 4, x + 2, bottom + 2, "2f2826")
    c.framed(13, floor - 17, 80, floor - 13, METAL_LOW, METAL_LINE)
    c.rect(14, floor - 16, 79, floor - 16, METAL_HI)
    paste_clean(c, f"{OUT}/WallItems/mailboxes.png", 1, 1)
    # Дверца 15 распахнута и свисает на петле, внутри конверт
    x, y = 47, 37
    c.rect(x + 1, y + 1, x + 22, y + 8, "20282d")
    c.rect(x + 9, y + 5, x + 19, y + 7, "a39e93")
    c.rect(x + 9, y + 5, x + 19, y + 5, "c3beb2")
    c.framed(x, y + 1, x + 4, y + 11, "7b8c96", "2c383f")
    c.dot(x + 3, y + 7, "a9adb5")
    # Пачка рекламы забыта на крышке
    c.rect(65, 7, 77, 7, "56656d")
    c.framed(64, 3, 76, 6, "b5a68a", "5d5344")
    c.rect(65, 4, 71, 4, "8a5d52")
    c.has_top = True
    c.save("mailboxes_floor")


def drape(c, x, y, w, length, tones, stripes=(), seed=0):
    """Ткань, перекинутая через леску: сверху светлый сгиб с провисом, складки отвесные, низ чуть волнистый."""
    hi, base, low, line = tones
    for i in range(w):
        wave = math.sin((x + i) / 4.3 + seed) + 0.6 * math.sin((x + i) / 2.6 + seed * 2)
        end = y + length + round(0.8 * math.sin(i / 5.0 + seed)) - (i in (0, w - 1))
        start = y + (i in (0, w - 1)) - (w > 20 and w * 0.3 < i < w * 0.6)
        c.rect(x + i, start, x + i, end, hi if wave > 1.0 else low if wave < -0.95 else base)
        for a, b, tone in stripes:
            c.rect(x + i, end - b, x + i, end - a, tone)
        c.rect(x + i, start, x + i, start + 1, hi)
        c.rect(x + i, end - 1, x + i, end - 1, low)
        c.dot(x + i, end, line)
        if i in (0, w - 1):
            c.rect(x + i, start, x + i, end, line)


def drying_rack():
    """Напольная сушилка 145 × 55 см, лески на высоте 100 см: одни вещи ближе, другие за ними."""
    c = Canvas(96, 104)
    low, near = 99, 35
    far = near - 31
    c.rect(6, low - 31, 91, low + 2, SHADOW)
    # Две рамы скрещены в глубину: одна стоит на дальней линии пола, вторая на ближней
    for x in (15, 81):
        tube(c, (x, near), (x, low - 26), (METAL, METAL_LOW, METAL_LOW, METAL_LINE))
    tube(c, (15, low - 31), (81, low - 31), (METAL, METAL_LOW, METAL_LOW, METAL_LINE))
    for x in (9, 88):
        tube(c, (x, far), (x, low), TUBE)
    tube(c, (10, low - 6), (87, low - 6), TUBE)
    # Верхняя рама с лесками
    tube(c, (3, far), (92, far), TUBE)
    for x in (9, 88):
        c.rect(x - 2, far - 2, x + 1, far + 2, METAL_LINE)
        c.rect(x - 1, far - 1, x, far, METAL)
    for k in range(1, 5):
        c.rect(4, far + k * 6, 91, far + k * 6, "a9a39f")
    drape(c, 55, far + 6, 25, 34, LINEN, (), 1)
    drape(c, 15, far + 18, 24, 21, GREEN, (), 4)
    # Ближние лески проходят перед тем, что висит на дальних
    for x0, x1, first, shade in ((55, 79, 2, LINEN[2]), (15, 38, 4, GREEN[2])):
        for k in range(first, 5):
            c.rect(x0, far + k * 6, x1, far + k * 6, "a9a39f" if shade == GREEN[2] else "e0d8d2")
            c.rect(x0 + 1, far + k * 6 + 1, x1 - 1, far + k * 6 + 1, shade)
    for x in (3, 92):
        tube(c, (x, far), (x, near), TUBE)
    tube(c, (3, near), (92, near), TUBE)
    # На ближней трубе: полотенца и штаны
    drape(c, 11, near - 1, 23, 34, OCHRE, ((4, 6, "bbb0aa"),), 1)
    drape(c, 40, near - 1, 12, 44, BLUE, (), 2)
    drape(c, 51, near - 1, 12, 44, BLUE, (), 5)
    c.rect(41, near + 2, 61, near + 3, "49515d")
    c.rect(51, near, 51, near + 7, "49515d")
    drape(c, 68, near - 1, 16, 27, BRICK, ((3, 4, "a8916c"), (6, 6, "a8916c")), 4)
    c.has_top = True
    c.save("drying_rack")


def ironing_board():
    """Гладильная доска 125 × 38 см, высота 85 см, на ней утюг и полотенце."""
    c = Canvas(86, 86)
    low, top, end = 80, 7, 81
    # Тень повторяет форму доски: слева сходится к носу
    for x in range(3, 83):
        half = 10 * min(1, (x - 1) / 22) ** 0.5
        c.rect(x, round(low - 8.5 - half), x, round(low - 8.5 + half), SHADOW)
    # Ноги крест-накрест, каждая кончается перекладиной вглубь
    for x in (18, 66):
        c.framed(x - 1, low - 18, x + 2, low, METAL_LOW, METAL_LINE)
        c.rect(x, low - 17, x, low - 1, METAL)
    tube(c, (66, low - 9), (20, top + 22), (METAL, METAL_LOW, METAL_LOW, METAL_LINE))
    tube(c, (18, low - 9), (64, top + 22), TUBE)
    c.framed(40, 48, 44, 52, METAL_LOW, METAL_LINE, 1)

    def is_board(x, y, lift=0):
        half = 10.5 * min(1, max(0, (x - 1) / 26)) ** 0.5
        dy = abs(y - lift - (top + 10.5))
        return 2 <= x <= end and dy <= half and (end - x) + (10.5 - dy) >= 2

    hi, base, shade, line = "6f7c86", "5f6b76", "49535d", "2d323b"
    solid(c, lambda x, y: is_board(x, y) or is_board(x, y, 1) or is_board(x, y, 3), line, lambda x, y: shade)
    solid(c, is_board, line, lambda x, y: hi if x % 9 < 2 else base)
    # Полотенце лежит поперёк доски; свисающая часть в тени, складка на ней уходит в сторону
    fold = top + 21
    for i in range(21):
        x, wave = 24 + i, round(0.8 * math.sin(i / 4))
        bottom = fold + 15 + wave - (i in (0, 20))
        c.rect(x, top + 1, x, fold - 1, "998e8a" if i in (6, 7) else "bbb0aa")
        c.rect(x, fold, x, fold, "cbc1ba")
        c.rect(x, fold + 1, x, bottom, "998e8a")
        for a in (3, 4, 6):
            c.dot(x, bottom - a, "49515d")
        c.rect(x, bottom - 1, x, bottom - 1, "817672")
        c.dot(x, bottom, WHITE_EDGE)
        c.dot(x, top + 1, "cbc1ba")
        if i in (0, 20):
            c.rect(x, top + 2, x, bottom, WHITE_EDGE)
    for j in range(14):
        c.rect(31 + j // 5, fold + 1 + j, 32 + j // 4, fold + 1 + j, "817672")
    c.path([(38, fold + 2), (39, fold + 11)], "817672")
    c.rect(35, fold + 17, 40, fold + 18, METAL_LINE)
    # Утюг носом влево: подошва, корпус, видимый верх, ручка над ним
    x0, y0 = 54, top + 14

    def sole(i, j, lift, inset=0):
        half = 4.2 * min(1, max(0, i + 1 - inset) / 9) ** 0.6 - inset * 0.4
        return inset <= i <= 18 - inset * 0.5 and abs(j + lift) <= half

    for y in range(top, top + 24):
        for x in range(x0 - 1, x0 + 22):
            if sole(x - x0 - 1, y - y0 - 1, 0):
                c.dot(x, y, shade)
    solid(c, lambda x, y: any(sole(x - x0, y - y0, k) for k in range(5)), "35211e", lambda x, y: "744a41")
    for i in range(1, 18):
        ys = [j for j in range(-12, 8) if sole(i, j, 0)]
        c.dot(x0 + i, y0 + max(ys) - 1, "a9a39f")
    solid(c, lambda x, y: sole(x - x0, y - y0, 4), "5c3a33", lambda x, y: "a07469")
    c.rect(x0 + 6, y0 - 9, x0 + 7, y0 - 4, "221e1f")
    c.rect(x0 + 15, y0 - 9, x0 + 16, y0 - 4, "221e1f")
    c.framed(x0 + 5, y0 - 12, x0 + 17, y0 - 9, "544c4e", "221e1f", 1)
    c.has_top = True
    c.save("ironing_board")


def vacuum():
    """Пылесос 45 × 28 × 26 см, труба со щёткой прислонена к нему справа, шланг дугой."""
    c = Canvas(54, 82)
    low = 77
    c.rect(3, low - 14, 38, low + 2, SHADOW)
    c.rect(39, low - 7, 51, low + 2, SHADOW)
    # Корпус: скруглённый верх глубиной 28 см, перед
    hi, base, shade, line = "8a5d52", "744a41", "5c3a33", "35211e"
    c.framed(5, low - 30, 36, low - 2, base, line, 5)
    c.rect(6, low - 8, 35, low - 7, shade)
    c.rect(9, low - 6, 32, low - 5, shade)
    c.rect(11, low - 4, 30, low - 3, shade)
    c.framed(5, low - 30, 36, low - 13, hi, line, 5)
    c.rect(6, low - 15, 35, low - 14, base, 1)
    c.rect(11, low - 28, 30, low - 28, "a07469")
    # Крышка мешка, кнопка
    c.framed(13, low - 26, 24, low - 17, base, shade, 2)
    c.framed(27, low - 25, 32, low - 19, "3a3436", "1f1b1c", 1)
    c.rect(28, low - 24, 31, low - 24, "6b6163")
    c.rect(6, low - 11, 35, low - 10, "3a3436")
    wheel(c, 28, low - 6, 6, spokes=4)
    c.framed(9, low - 6, 15, low, "2b2728", "1f1b1c", 2)
    c.rect(11, low - 5, 13, low - 5, "5b5557")
    # Щётка на полу и труба
    c.framed(34, low - 7, 50, low, "3a3436", "1f1b1c", 1)
    c.rect(35, low - 6, 49, low - 4, "544c4e", 1)
    c.rect(35, low - 3, 49, low - 3, "1f1b1c")
    c.framed(38, low - 11, 43, low - 5, "3a3436", "1f1b1c", 1)
    tube(c, (41, low - 10), (38, 14), TUBE)
    # Зажим на борту держит трубу
    c.framed(34, low - 23, 43, low - 18, "3a3436", "1f1b1c", 1)
    c.rect(35, low - 22, 42, low - 22, "6b6163")
    # Рукоятка изгибается влево и переходит в шланг
    curve = [(37.5, 15), (37, 10), (34, 6), (30, 4), (25, 3), (19, 4), (13, 8), (8, 15), (5, 24), (3, 34), (4, 44), (7, 52), (10, 57)]
    points = []
    for (x0, y0), (x1, y1) in zip(curve, curve[1:]):
        n = round(math.hypot(x1 - x0, y1 - y0) * 2)
        points += [(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, math.atan2(y1 - y0, x1 - x0)) for i in range(n)]
    grip = sum(1 for p in points if p[0] >= 30)
    for r, is_core in ((2.2, False), (1.3, True)):
        for n, (px, py, _) in enumerate(points):
            tone = "1f1b1c" if not is_core else "3a3436" if n < grip else ("605859", "605859", "605859", "332e30", "332e30", "332e30")[n % 6]
            for j in range(-3, 4):
                for i in range(-3, 4):
                    if math.hypot(round(px) + i - px, round(py) + j - py) <= r:
                        c.dot(round(px) + i, round(py) + j, tone)
    c.path([(36, 9), (34, 5), (31, 3)], "6b6163")
    c.framed(28, 1, 31, 6, "8c8587", "1f1b1c")
    c.framed(35, 14, 40, 17, "544c4e", "1f1b1c")
    c.framed(7, low - 21, 13, low - 16, "3a3436", "1f1b1c", 1)
    c.rect(8, low - 20, 12, low - 20, "6b6163")
    c.has_top = True
    c.save("vacuum")


def sack(c, x0, y, w, depth, front, tones, seed, sag):
    """Бумажный мешок лежит плашмя: бока волной, верх просел. y — нижняя строка."""
    top, tone, low, line = tones

    def edges(j):
        return x0 + 1 + round(0.9 * math.sin(j / 5 + seed)), x0 + w - 2 + round(0.9 * math.sin(j / 6 + seed * 2))

    def inside(i, j):
        k = j - (y - depth - front + 1)
        if not 0 <= k < depth + front:
            return False
        a, b = edges(k)
        dip = round(sag * math.sin(math.pi * min(1, max(0, (i - a) / max(1, b - a)))))
        return a <= i <= b and k >= dip

    solid(c, inside, line, lambda i, j: top if j <= y - front + round(math.sin(i / 4 + seed)) else tone if j < y - 2 else low)


def stepladder():
    """Стремянка 110 см с ведром краски на площадке, рядом два мешка смеси 40 × 45 см."""
    c = Canvas(68, 112)
    low = 107
    c.rect(1, low - 34, 35, low + 2, SHADOW)
    c.rect(36, low - 34, 66, low + 2, SHADOW)
    # Задняя рама уходит вниз за ступени, стоит на 60 см дальше
    for x in (7, 27):
        tube(c, (x, low - 82), (x, low - 34), (METAL_LOW, METAL_LOW, METAL_LOW, METAL_LINE))
    tube(c, (7, low - 46), (27, low - 46), (METAL_LOW, METAL_LOW, METAL_LOW, METAL_LINE))
    # Ступени: сверху светлая плоскость 10 см, под ней кромка
    for i in range(1, 5):
        y, inset = low - i * 17, i // 2
        c.framed(3 + inset, y - 6, 31 - inset, y + 2, METAL_LOW, METAL_LINE)
        c.rect(4 + inset, y - 5, 30 - inset, y - 1, METAL_HI)
        c.rect(4 + inset, y - 5, 30 - inset, y - (3 if i == 4 else 5), METAL)
        c.rect(4 + inset, y, 30 - inset, y, METAL_LINE)
    for a, b in ((2, 5), (32, 29)):
        tube(c, (a, low - 3), (b, low - 84), TUBE)
        # Резиновый башмак
        c.framed(a - 2, low - 4, a + 2, low, "2b2728", "1f1b1c")
        c.rect(a - 1, low - 4, a + 1, low - 4, "4a4648")
    # Площадка наверху
    c.framed(2, low - 95, 32, low - 80, METAL_LOW, METAL_LINE, 1)
    c.rect(3, low - 94, 31, low - 84, METAL_HI, 1)
    c.rect(3, low - 83, 31, low - 83, METAL_LINE)
    # Ведро с краской: жесть, краска под самый обод, потёк через край, дужка опущена на перед
    c.rect(11, low - 88, 28, low - 85, "605859")
    c.cylinder(18, low - 87, 16, 12, "8c7f6a", "a39680", "3f3630", "3b322a")
    solid(c, lambda x, y: is_in_ellipse(x, y, 18, low - 102, 8, 4), "3b322a", lambda x, y: "a9a39f")
    solid(c, lambda x, y: is_in_ellipse(x, y, 18, low - 101.5, 6.2, 2.7), "bbb0aa", lambda x, y: "cbc1ba")
    for x, length in ((20, 5), (21, 8), (22, 6)):
        c.rect(x, low - 100, x, low - 99 + length, "cbc1ba")
    for i in range(14):
        c.dot(11 + i, low - 97 + round(6 * math.sin(math.pi * i / 13)), "4a4036")
    # Капли краски на ступенях
    for x, y in ((12, 71), (13, 71), (22, 54), (9, 37)):
        c.dot(x, low - y, "cbc1ba")
    # Мешки: нижний расплющен, верхний лежит криво
    sack(c, 37, low, 28, 12, 9, ("a1948a", "978a80", "85796f", "4a3f38"), 1.0, 0)
    c.rect(39, low - 9, 62, low - 8, "6f645c")
    sack(c, 38, low - 9, 26, 24, 10, ("bdb2a8", "aa9d92", "8d8076", "4a3f38"), 2.6, 1)
    c.path([(42, low - 4), (47, low - 3)], "85796f")
    c.path([(55, low - 2), (60, low - 5)], "85796f")
    c.path([(44, low - 17), (46, low - 12)], "8d8076")
    # Печать на верхнем мешке, стежки по заднему шву
    y = low - 9
    c.rect(41, y - 26, 60, y - 20, "59626e")
    c.rect(44, y - 24, 57, y - 23, "bdb2a8")
    c.rect(44, y - 21, 52, y - 21, "bdb2a8")
    c.rect(43, y - 16, 55, y - 16, "85796f")
    c.rect(43, y - 14, 50, y - 14, "85796f")
    for x in range(41, 61, 3):
        c.rect(x, y - 29, x + 1, y - 29, "85796f")
    c.has_top = True
    c.save("stepladder")


def plump(c, x, y, w, dent, fold):
    """Заново набивает подушку draw.cushion: вмятина мягким пятном не по центру и одна складка от угла."""
    for j in range(1, 27):
        inset = {1: 3, 2: 2, 25: 3, 26: 4}.get(j, 1) + 1
        for i in range(inset, w - inset):
            low = j > 20 + 2 * abs((i + 0.5) / w * 2 - 1)
            c.dot(x + i, y + j, WHITE_MID if low else WHITE_HI)
    cx, cy, rx, ry = dent
    for j in range(28):
        for i in range(w):
            if is_in_ellipse(i, j, cx, cy, rx + math.sin(j) * 0.8, ry):
                c.dot(x + i, y + j, WHITE)
    c.path([(x + a, y + b) for a, b in fold], WHITE_LOW)


def mattress():
    """Матрас на полу 90 × 200 × 18 см: полосатый тик, подушка, сложенный плед."""
    c = Canvas(64, 130)
    bottom, right = 126, 60
    front = bottom - 12

    def edges(y):
        return 1 + (y in range(22, 34)) + (y in range(88, 104)), right - (y in range(14, 30)) - (y in range(80, 97))

    def is_in(x, y):
        a, b = edges(y)
        return 2 <= y <= bottom and a <= x <= b and min(x - a, b - x) + min(y - 2, bottom - y) >= 2

    stripes = [x + d for x in range(8, right - 3, 9) for d in (0, 1)]
    c.rect(3, 8, right + 1, bottom + 2, SHADOW)
    solid(c, is_in, WHITE_EDGE, lambda x, y: ("8d8f94" if x in stripes else WHITE if y < 5 else WHITE_MID) if y < front else
          ("73757b" if x in stripes else WHITE_LINE if y > bottom - 3 or y == front + 1 else WHITE_LOW))
    # Кант: светлая нитка, у углов опускается
    for x in range(2, right):
        y = front + (x < 4 or x > right - 3)
        c.dot(x, y, "a3a5a8" if x in stripes else WHITE)
    for y in range(44, 78, 13):
        for x in range(13, right - 4, 18):
            y0 = y + (x + y) % 3 - 1
            c.rect(x, y0, x + 1, y0, WHITE_LINE)
            if (x + y) % 4:
                c.dot(x, y0 + 1, WHITE_HI)
            else:
                c.rect(x - 1, y0 + 1, x + 2, y0 + 1, WHITE_LOW)
    draw.cushion(c, 9, 7, 43, 1)
    plump(c, 9, 7, 43, (17, 12, 9, 4), ((38, 4), (34, 7), (31, 8)))
    # Тень подушки не стирает полосы
    for x in stripes:
        for y in range(34, 40):
            if c.px[x, y][:3] == draw.color(WHITE_LOW)[:3]:
                c.dot(x, y, "74767b")
    c.path([(6, 36), (10, 40)], WHITE_LOW)
    # Сложенный плед в ногах: слои неровные, клетка идёт через сгиб
    base, band, cross, shade, line = BLUE_PLAID

    def is_plaid(x, y):
        a, b = 9 - (y > 98) + (y in range(82, 87)), 50 + (y in range(84, 94)) + (y > 101)
        return 78 + (x in range(24, 38)) <= y <= 107 + (x > 30) and a <= x <= b and min(x - a, b - x) + min(y - 78, 108 - y) >= 2

    for x in range(10, 53):
        for y in (108, 109):
            c.dot(x, y, "74767b" if x in stripes else WHITE_LOW)

    def plaid(x, y):
        n = (x % 20 < 9) + (y in range(84, 93))
        if y in (102, 105):
            return line
        if y > 101:
            return (shade, "363d48")[x % 20 < 9]
        return "6d7480" if y < 81 else "404752" if x == 38 + (y - 86) // 4 and y in range(86, 99) else (base, band, cross)[n]

    solid(c, is_plaid, line, plaid)
    c.path([(6, 104), (9, 109)], WHITE_LOW)
    c.has_top = True
    c.save("mattress")


def bunk_bed():
    """Двухъярусная кровать 90 × 200 см, высота 165 см: изголовье у дальней стены, лесенка на торце."""
    single = Image.open(f"{OUT}/bed.png").convert("RGBA")
    c = Canvas(single.width, 236)
    right, low = single.width - 2, 231
    deck = 134
    beam = deck + 15
    c.rect(1, 100, right + 1, low + 2, SHADOW)
    # Верхний ярус — та же кровать, поднятая на стойки
    for y in range(deck):
        for x in range(single.width):
            if single.getpixel((x, y))[3] == 255:
                c.px[x, y] = single.getpixel((x, y))
    plump(c, 9, 20, 47, (29, 14, 10, 4), ((4, 21), (9, 18), (12, 18)))
    # Ограждение вдоль боков от самого изголовья: видна его верхняя грань
    for x in (1, right - 4):
        c.framed(x, 13, x + 4, deck - 6, WOOD_TOP, WOOD_LINE)
        c.rect(x + 3, 14, x + 3, deck - 7, WOOD)
    # Торец: под балкой видна нижняя постель, вглубь она уходит в тень
    c.rect(1, deck, right, low - 2, WOOD_LINE)
    tones = (BLUE_PLAID[0], BLUE_PLAID[1], BLUE_PLAID[2])
    for y in range(beam, low - 26):
        for x in range(7, right - 5):
            depth = low - 27 - y + round(1.4 * math.sin(x / 5.3 + y // 14 * 2))
            k = 1 if depth < 14 else 0.8 if depth < 28 else 0.62 if depth < 40 else 0.45
            n = (x % 22 in range(8, 17)) + ((low - y) % 26 in range(6, 14))
            c.dot(x, y, tuple(round(v * k) for v in draw.color(tones[n])[:3]) + (255,))
    c.rect(7, low - 28, right - 6, low - 27, "414752")
    c.path([(17, low - 30), (19, low - 48)], "404752")
    c.path([(50, low - 34), (48, low - 52)], "3b424d")
    c.rect(7, beam, right - 6, beam + 2, "1f2229")
    # Верхняя и нижняя балки торца
    c.framed(5, deck - 5, right - 4, beam - 1, WOOD, WOOD_LINE)
    c.rect(6, deck - 4, right - 5, deck - 2, WOOD_TOP)
    c.rect(6, deck - 1, right - 5, deck - 1, WOOD_LINE)
    c.rect(6, beam - 3, right - 5, beam - 2, WOOD_DARK)
    c.framed(5, low - 27, right - 4, low - 9, WOOD, WOOD_LINE)
    c.rect(6, low - 26, right - 5, low - 25, WOOD_TOP)
    c.rect(6, low - 11, right - 5, low - 10, WOOD_DARK)
    c.rect(7, low - 8, right - 6, low - 1, (0, 0, 0, 0x90))
    # Стойки
    for x in (1, right - 5):
        c.framed(x, deck - 12, x + 5, low, WOOD, WOOD_LINE)
        c.rect(x + 1, deck - 11, x + 4, deck - 8, WOOD_TOP)
        c.rect(x + 1, deck - 7, x + 4, deck - 7, WOOD_LINE)
        c.rect(x + 1, deck - 6, x + 1, low - 1, WOOD_TOP)
        c.rect(x + 4, deck - 6, x + 4, low - 1, WOOD_DARK)
    # Лесенка зацеплена за верхнюю балку и стоит на полу чуть ближе стоек
    for y in range(deck + 20, low - 6, 17):
        c.rect(27, y + 6, 42, y + 6, (0x20, 0x18, 0x18, 255))
        c.framed(26, y, 43, y + 5, WOOD, WOOD_LINE)
        c.rect(27, y + 1, 42, y + 2, WOOD_TOP)
    for x in (24, 42):
        c.framed(x, deck - 5, x + 3, low + 2, WOOD, WOOD_LINE)
        c.rect(x + 1, deck - 4, x + 1, low + 1, WOOD_TOP)
        c.rect(x + 1, deck - 4, x + 2, deck - 3, "8f7c6f")
    c.has_top = True
    c.save("bunk_bed")


ALL = mailboxes_floor, bunk_bed, drying_rack, ironing_board, vacuum, stepladder, mattress

if __name__ == "__main__":
    draw.OUT = OUT
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()

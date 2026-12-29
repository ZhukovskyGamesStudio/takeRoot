"""Рисует инженерное оборудование домов и теплового пункта: щиты, узел ввода тепла, газовый счётчик, насосы, теплообменник.
Запуск из корня: python Tools/ArtGeneration/networks_indoor.py [имя ...], без имён рисует всё.

Всё заводское и ровное: самоделки со скрученными проводами строят поселенцы."""
import math
import os
import sys
import numpy as np
import guard  # не даёт писать поверх нарисованного
import draw
import solids
from draw import Canvas, SHADOW, top_px, is_in_ellipse
from courtyard import drum, finish, picker, rod, tones
from garages import fit_opening, hinge, leaf
from solids import Scene, box, post, rod_d, union

OUT = "Assets/Sprites/Generated/Networks/Indoor"

# Крашенная серым сталь шкафов: обводка, тень, низ, перед, свет, верх
STEEL = "3a3c3f", "62656a", "7a7d81", "8f9295", "a3a5a6", "b4b5b4"
PLATE_YELLOW, PLATE_LINE = "c0a03c", "26241d"
GLASS, GLASS_SHADE = "4a5157", "33393e"


def warning(c, cx, top, rows):
    """Жёлтый треугольник с молнией. cx — левый из двух средних столбцов."""
    for i in range(rows):
        reach = min(i // 2 + (i > 0), rows // 2)
        c.rect(cx - reach, top + i, cx + 1 + reach, top + i, PLATE_LINE)
        if 1 < i < rows - 1:
            c.rect(cx - reach + 1, top + i, cx + reach, top + i, PLATE_YELLOW)
    # Зигзаг: штрих влево, полка, штрих влево до острия
    first = top + rows - 9
    for i, (x0, x1) in enumerate(((1, 1), (0, 1), (0, 0), (0, 2), (1, 1), (0, 1), (0, 0))):
        c.rect(cx + x0, first + i, cx + x1, first + i, PLATE_LINE)


def door(c, x0, y0, x1, y1, k=STEEL):
    """Дверца вровень с корпусом: щель вокруг, сверху свет на отогнутой кромке, снизу тень."""
    c.framed(x0, y0, x1, y1, k[3], k[1])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, k[4])
    c.rect(x0 + 1, y0 + 1, x0 + 1, y1 - 1, k[4])
    c.rect(x0 + 1, y1 - 1, x1 - 1, y1 - 1, k[2])
    c.rect(x1 - 1, y0 + 2, x1 - 1, y1 - 1, k[2])


def lock(c, x, y, k=STEEL):
    """Круглая личинка под ключ, под ней тень."""
    c.rect(x, y, x + 3, y + 3, k[0], 1)
    c.rect(x + 1, y + 1, x + 2, y + 2, k[5])
    c.dot(x + 2, y + 2, k[0])
    c.rect(x + 1, y + 4, x + 3, y + 4, k[2])


def hinges(c, x, *rows):
    """Петля: две втулки на штыре, между ними стык."""
    for y in rows:
        c.rect(x, y, x, y + 5, STEEL[5])
        c.rect(x + 1, y, x + 1, y + 5, STEEL[1])
        c.rect(x, y + 3, x + 1, y + 3, STEEL[0])
        c.rect(x, y + 6, x + 1, y + 6, STEEL[0])


def floor_board():
    """Этажный щит 95 на 100 см, глубиной 16: сверху автоматы, под ними четыре счётчика за окошками, справа отсек связи."""
    w, depth, front_height = 62, 16, 65
    top = top_px(depth)
    c = Canvas(w + 2, top + front_height + 6)
    c.rect(3, top + 6, w + 1, c.im.height - 1, SHADOW)
    front = c.box(0, 0, w - 1, depth, front_height, (STEEL[5], STEEL[5], STEEL[3]), STEEL[0])
    bottom = front + front_height - 2
    c.rect(1, bottom, w - 2, bottom, STEEL[2])
    split = 40
    door(c, 4, front + 3, split, front + 22)
    door(c, 4, front + 24, split, bottom - 3)
    door(c, split + 2, front + 3, w - 5, bottom - 3)
    hinges(c, 3, front + 6, front + 15, front + 28, front + 52)
    hinges(c, w - 5, front + 8, front + 50)
    warning(c, 20, front + 6, 13)
    lock(c, split - 6, front + 10)
    lock(c, split - 6, front + 40)
    lock(c, split + 5, front + 30)
    for x, row, is_dim in ((9, front + 29, False), (22, front + 29, True), (9, front + 44, False), (22, front + 44, False)):
        meter_window(c, x, row, is_dim)
    c.save("floor_board")


def meter_window(c, x, y, is_dim):
    """Окошко в дверце, за стеклом счётчик: светлый корпус, табло, огонёк. У одного табло погасло."""
    c.rect(x, y, x + 9, y + 9, STEEL[1])
    c.rect(x + 1, y + 1, x + 9, y + 9, STEEL[4])
    c.rect(x + 1, y + 1, x + 8, y + 8, GLASS)
    c.rect(x + 1, y + 1, x + 8, y + 1, GLASS_SHADE)
    c.rect(x + 2, y + 2, x + 7, y + 8, "b5b1a8")
    c.rect(x + 3, y + 4, x + 6, y + 5, "85827a" if is_dim else "2c3033")
    c.dot(x + 6, y + 7, "85827a" if is_dim else "a8473d")


# Буквы 3×5 для таблички щита
LETTERS = {"В": "110101110101110", "Р": "110101110100100", "У": "101101010010100"}
# Буквы высотой 6 для двери
WIDE = {"Т": "111110010000100001000010000100", "Е": "111110001110100010001111", "П": "111110011001100110011001", "Л": "011101010101010101011001", "О": "011010011001100110010110",
        "В": "111010011110100110011110", "Й": "100110011011110110011001", "У": "100110010111000100101100", "Н": "100110011111100110011001", "К": "100110101100101010011001"}


def write_wide(c, x, y, text, tone):
    for letter in text:
        rows = WIDE[letter]
        width = len(rows) // 6
        for k, bit in enumerate(rows):
            if bit == "1":
                c.dot(x + k % width, y + k // width, tone)
        x += width + 1


def write(c, x, y, text, tone):
    for i, letter in enumerate(text):
        for k, bit in enumerate(LETTERS[letter]):
            if bit == "1":
                c.dot(x + i * 4 + k % 3, y + k // 3, tone)


def louvre(c, x0, x1, y, count, k=STEEL):
    """Жалюзи: щель под отогнутой кромкой."""
    for i in range(count):
        c.rect(x0, y + i * 4, x1, y + i * 4, k[4])
        c.rect(x0, y + i * 4 + 1, x1, y + i * 4 + 1, k[0])


def main_board():
    """Вводный щит дома: шкаф 97 на 150 см, глубиной 45. Слева ввод с рубильником и лампами фаз, справа учёт."""
    w, depth, front_height = 62, 45, 96
    top = top_px(depth)
    c = Canvas(w + 2, top + front_height + 5)
    end = c.im.height - 1
    c.rect(3, end - 14, w + 1, end, SHADOW)
    front = c.box(0, 0, w - 1, depth, front_height, (STEEL[5], STEEL[5], STEEL[3]), STEEL[0])
    bottom = front + front_height - 2
    # Цоколь утоплен под корпус
    c.rect(0, bottom - 4, w - 1, bottom + 1, (0, 0, 0, 0))
    c.rect(0, bottom - 4, w - 1, bottom - 4, STEEL[0])
    c.rect(2, bottom - 3, w - 3, bottom + 1, STEEL[0])
    c.rect(3, bottom - 1, w - 4, bottom, "4a4c50")
    c.rect(1, bottom - 5, w - 2, bottom - 5, STEEL[2])
    door(c, 3, front + 2, 30, bottom - 7)
    door(c, 31, front + 2, w - 4, bottom - 7)
    hinges(c, 2, front + 9, front + 70)
    hinges(c, w - 4, front + 9, front + 70)
    # Лампы трёх фаз под табличкой
    c.framed(8, front + 7, 25, front + 15, "c9c4bb", STEEL[1])
    write(c, 11, front + 9, "ВРУ", "2c2e31")
    for x, tone, light in ((9, "a98a34", "d2b65e"), (15, "4c7350", "7da07c"), (21, "8e3f38", "bd6b60")):
        c.rect(x, front + 20, x + 3, front + 23, STEEL[0], 1)
        c.rect(x + 1, front + 21, x + 2, front + 22, tone)
        c.dot(x + 1, front + 21, light)
    # Рукоятка рубильника на жёлтом щитке, стоит вертикально: включено
    c.framed(11, front + 31, 22, front + 46, PLATE_YELLOW, STEEL[0])
    c.rect(12, front + 32, 21, front + 32, "d3b75a")
    c.rect(14, front + 40, 20, front + 44, "6b5a2a", 1)
    c.rect(14, front + 38, 19, front + 43, STEEL[0], 1)
    c.rect(15, front + 39, 18, front + 41, STEEL[3])
    c.rect(15, front + 33, 18, front + 41, "5f2722")
    c.rect(16, front + 33, 17, front + 40, "a8473d")
    c.rect(16, front + 33, 17, front + 34, "c96a5c")
    # Учёт: длинное окошко, за ним два счётчика
    c.rect(36, front + 7, 53, front + 20, STEEL[1])
    c.rect(37, front + 8, 53, front + 20, STEEL[4])
    c.rect(37, front + 8, 52, front + 19, GLASS)
    c.rect(37, front + 8, 52, front + 9, GLASS_SHADE)
    for x in (38, 46):
        c.rect(x, front + 11, x + 5, front + 19, "b5b1a8")
        c.rect(x + 1, front + 13, x + 4, front + 14, "2c3033")
    warning(c, 44, front + 31, 15)
    # Ручка с замком на ведущей створке
    c.rect(34, front + 50, 36, front + 60, STEEL[0])
    c.rect(34, front + 51, 35, front + 59, STEEL[2])
    c.rect(34, front + 51, 34, front + 59, STEEL[5])
    lock(c, 34, front + 63)
    lock(c, 25, front + 63)
    louvre(c, 9, 24, front + 70, 3)
    louvre(c, 37, 52, front + 70, 3)
    c.save("main_board")


# ---------- Трубы ----------

PIPE_RED = "3f2622", "653a33", "7d483f", "94594d", "ab7264"
PIPE_BLUE = "26323c", "3c5163", "4a6579", "5d7b90", "7b97a9"
ROSETTE = "3a3c42", "5b6066", "7c8186", "9a9fa3"
CHROME = "3a3c42", "6f747a", "9a9fa3", "c4c8c9", "e4e6e4"
IRON = "2d2f33", "4b4e53", "64686d", "7f8387", "9a9d9f"
BRASS = "4a3c22", "7d6838", "a08a4e", "d3b573"
YELLOW = "4f3d1c", "87692d", "a98639", "c4a14c", "dabd70"


def route(points, bends):
    """Осевая линия трубы: прямые между точками, углы скруглены дугами. Возвращает густой список точек."""
    out = [points[0]]
    for before, corner, after, bend in zip(points, points[1:], points[2:], bends):
        def toward(target):
            dx, dy = target[0] - corner[0], target[1] - corner[1]
            size = math.hypot(dx, dy)
            return dx / size, dy / size
        a, b = toward(before), toward(after)
        center = corner[0] + (a[0] + b[0]) * bend, corner[1] + (a[1] + b[1]) * bend
        for i in range(25):
            t = math.pi / 2 * i / 24
            out.append((center[0] - b[0] * bend * math.cos(t) - a[0] * bend * math.sin(t), center[1] - b[1] * bend * math.cos(t) - a[1] * bend * math.sin(t)))
    return out + [points[-1]]


def pipe(c, points, radius, k, *bends, has_caps=False):
    """Круглая труба: свет сверху и слева, снизу и справа тень, на колене он переходит плавно."""
    line = route(points, bends)
    for y in range(c.im.height):
        for x in range(c.im.width):
            best = None
            for (ax, ay), (bx, by) in zip(line, line[1:]):
                dx, dy = bx - ax, by - ay
                size = dx * dx + dy * dy
                if not size:
                    continue
                t = ((x + 0.5 - ax) * dx + (y + 0.5 - ay) * dy) / size
                if not has_caps and ((t < 0 and (ax, ay) == line[0]) or (t > 1 and (bx, by) == line[-1])):
                    continue
                t = min(1, max(0, t))
                ox, oy = x + 0.5 - ax - dx * t, y + 0.5 - ay - dy * t
                off = math.hypot(ox, oy)
                if off <= radius and (best is None or off < best[0]):
                    best = off, ox, oy
            if best:
                off, ox, oy = best
                lit = -(ox * 0.8 + oy * 1.1) / radius
                c.dot(x, y, k[0] if off > radius - 1 else k[4] if lit >= 0.35 + 0.12 * (radius > 2.3) else k[3] if lit >= -0.05 else k[2] if lit > -0.35 - 0.12 * (radius > 2.3) else k[1])


def ring(c, x0, x1, y0, y1, k):
    """Фланец ребром к нам: узкая стоячая пластина на горизонтальной трубе."""
    c.rect(x0, y0, x1, y1, k[0])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, k[2])
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 3, k[4])
    c.rect(x0 + 1, y1 - 3, x1 - 1, y1 - 1, k[1])
    # Стяжные болты через пару фланцев
    for y in (y0 + 3, y1 - 4):
        c.rect(x0, y, x1, y, k[0])


def handwheel(c, cx, cy, k=("4a201c", "7a352e", "a8473d", "c96a5c")):
    """Маховик задвижки: лежит плашмя, сверху виден эллипсом, сквозь него стена, посередине ступица на спице."""
    rows = "....000000....", "..0033333300..", ".033......330.", "0320......0230", "02111100111120", "0220......0220", ".022222222220.", "..0022222200..", "....000000...."
    for j, row in enumerate(rows):
        for i, tone in enumerate(row):
            if tone != ".":
                c.dot(cx - 7 + i, cy - 4 + j, k[int(tone)])


def gate_valve(c, cx, cy, k=IRON):
    """Задвижка на горизонтальной трубе: чугунный корпус между фланцами, крышка, шток и маховик."""
    c.rect(cx - 2, cy - 19, cx + 1, cy - 11, k[0])
    c.rect(cx - 1, cy - 19, cx - 1, cy - 11, k[4])
    c.rect(cx, cy - 19, cx, cy - 11, k[2])
    handwheel(c, cx, cy - 19)
    c.rect(cx - 4, cy - 12, cx + 3, cy - 5, k[0], 1)
    c.rect(cx - 3, cy - 11, cx + 2, cy - 5, k[2])
    c.rect(cx - 3, cy - 11, cx - 2, cy - 5, k[4])
    c.rect(cx - 3, cy - 11, cx + 2, cy - 10, k[4])
    c.rect(cx - 1, cy - 11, cx, cy - 11, k[0])
    c.rect(cx - 5, cy - 7, cx + 4, cy + 6, k[0], 2)
    c.rect(cx - 4, cy - 6, cx + 3, cy + 5, k[2], 2)
    c.rect(cx - 4, cy - 5, cx + 3, cy - 2, k[3], 1)
    c.rect(cx - 3, cy - 5, cx, cy - 4, k[4])
    c.rect(cx - 3, cy + 3, cx + 2, cy + 5, k[1], 1)
    c.rect(cx - 4, cy - 7, cx + 3, cy - 7, k[0])
    ring(c, cx - 8, cx - 5, cy - 7, cy + 6, k)
    ring(c, cx + 4, cx + 7, cy - 7, cy + 6, k)


def flow_meter(c, cx, cy, k=("33424c", "586a75", "758893", "8fa2ac", "a9b9c1")):
    """Расходомер: гладкий цилиндр между фланцами, сверху головка с кабелем к вычислителю."""
    c.rect(cx - 3, cy - 9, cx + 2, cy - 5, k[0])
    c.rect(cx - 2, cy - 8, cx + 1, cy - 5, k[2])
    c.framed(cx - 5, cy - 15, cx + 4, cy - 9, "c3c0b8", "4e4a44")
    c.rect(cx - 4, cy - 14, cx + 3, cy - 13, "d9d6cc")
    for y, tone in zip(range(cy - 6, cy + 6), (k[0], k[4], k[4], k[3], k[3], k[3], k[2], k[2], k[2], k[1], k[1], k[0])):
        c.rect(cx - 5, y, cx + 4, y, tone)
    ring(c, cx - 8, cx - 5, cy - 7, cy + 6, k)
    ring(c, cx + 4, cx + 7, cy - 7, cy + 6, k)


def cast_shadow(c, dx, dy, floor=None, smooth=0):
    """Тень на стене за тем, что от неё отступает."""
    out = Canvas(c.im.width, c.im.height)
    for y in range(c.im.height if floor is None else floor):
        row = [0 <= x - dx and 0 <= y - dy and c.im.getpixel((x - dx, y - dy))[3] == 255 for x in range(c.im.width)]
        # Щели и выступы уже smooth пикселей на ровной стене выглядят мусором
        for value in (True, False) if smooth else ():
            start = 0
            for x in range(1, len(row) + 1):
                if x == len(row) or row[x] != row[start]:
                    if row[start] != value and x - start < smooth and 0 < start and x < len(row):
                        row[start:x] = [value] * (x - start)
                    start = x
        for x, is_dark in enumerate(row):
            if is_dark:
                out.dot(x, y, SHADOW)
    out.im.alpha_composite(c.im)
    c.im, c.px = out.im, out.im.load()


def gauge(c, cx, cy, pipe_top, tilt=2):
    """Манометр 16 см на отводе: круг у стены остаётся кругом. cx — правый из двух средних столбцов."""
    c.rect(cx - 2, cy + 4, cx + 1, pipe_top, IRON[0])
    c.rect(cx - 1, cy + 4, cx, pipe_top, BRASS[2])
    c.rect(cx - 1, cy + 4, cx - 1, pipe_top, BRASS[3])
    for radius, tone in ((5.5, IRON[0]), (4.4, "d9d6cc")):
        for a in range(-6, 6):
            for b in range(-6, 6):
                if math.hypot(a + 0.5, b + 0.5) <= radius:
                    c.dot(cx + a, cy + b, tone)
    c.path([(cx, cy), (cx + tilt, cy - 2)], "93403a")
    c.dot(cx - 1, cy, IRON[0])


def thermometer(c, cx, bottom):
    """Спиртовой термометр в латунной оправе, стоит в гильзе на трубе."""
    c.rect(cx - 2, bottom - 15, cx + 1, bottom, BRASS[0])
    c.rect(cx - 1, bottom - 14, cx, bottom - 4, "dcdad2")
    c.rect(cx, bottom - 10, cx, bottom - 4, "93403a")
    c.rect(cx - 1, bottom - 3, cx, bottom, BRASS[2])


def floor_collar(c, cx, floor):
    """Кольцо на полу, в которое уходит труба: плоский эллипс, под ним тень."""
    for rows, tone in ((range(floor - 3, floor + 4), IRON[0]), (range(floor - 2, floor + 3), IRON[3])):
        for y in rows:
            half = (7 if tone == IRON[0] else 6) - (0 if abs(y - floor) < 2 else 1 if abs(y - floor) == 2 else 3)
            c.rect(cx - half, y, cx + half - 1, y, tone)


def heat_node():
    """Узел ввода тепла 1,5 м: подача и обратка выходят из пола, на каждой задвижка, расходомер, манометр и термометр."""
    c = Canvas(96, 108)
    supply, back, floor = 45, 82, 103
    # Кабели от расходомеров к вычислителю идут по стене за трубами
    c.rect(47, 20, 47, 32, "26262a")
    c.path([(55, 20), (55, 24), (56, 25), (58, 25)], "26262a")
    c.rect(58, 25, 58, back - 13, "26262a")
    for x in (9, 24, 72, 87):
        floor_collar(c, x, floor)
    pipe(c, [(9, floor), (9, supply), (87, supply), (87, floor)], 4, PIPE_RED, 9, 9)
    pipe(c, [(24, floor), (24, back), (72, back), (72, floor)], 4, PIPE_BLUE, 9, 9)
    for x, k in ((9, PIPE_RED), (87, PIPE_RED), (24, PIPE_BLUE), (72, PIPE_BLUE)):
        c.rect(x - 2, floor, x + 1, floor, k[1])
    gate_valve(c, 26, supply)
    gauge(c, 38, supply - 13, supply - 4)
    flow_meter(c, 50, supply)
    thermometer(c, 62, supply - 4)
    gate_valve(c, 73, supply)
    gate_valve(c, 39, back)
    gauge(c, 50, back - 13, back - 4, 0)
    flow_meter(c, 61, back)
    # Вычислитель теплосчётчика на стене над трубами
    k = "4e4a44", "8d8880", "a9a39a", "bdb7ad", "cdc7bd", "d6d1c7"
    front = c.box(37, 0, 60, 10, 15, (k[5], k[5], k[3]), k[0])
    c.rect(38, front + 13, 59, front + 13, k[2])
    c.framed(40, front + 2, 51, front + 7, "8d9a7c", k[1])
    for x in (42, 44, 46, 49):
        c.rect(x, front + 4, x, front + 5, "39402f")
    c.rect(54, front + 2, 57, front + 3, "4d6b86")
    c.rect(54, front + 6, 57, front + 7, k[1])
    cast_shadow(c, 3, 5, floor, 6)
    # Тень тарелок на полу
    under = Canvas(96, 108)
    for x in (9, 24, 72, 87):
        for y, a, b in ((floor + 1, 0, 9), (floor + 2, -3, 9), (floor + 3, -4, 8), (floor + 4, -2, 6)):
            under.rect(x + a, y, x + b, y, SHADOW)
    for y in range(c.im.height):
        for x in range(c.im.width):
            if under.im.getpixel((x, y))[3] and not c.im.getpixel((x, y))[3]:
                c.dot(x, y, SHADOW)
    c.save("heat_node")


def rosette(c, cx, cy, k, radius=4):
    """Круглая чашка на стене, где труба уходит в неё."""
    for a in range(-radius, radius):
        for b in range(-radius, radius):
            far = math.hypot(a + 0.5, b + 0.5)
            if far <= radius + 0.1:
                c.dot(cx + a, cy + b, k[0] if far > radius - 0.9 else k[3] if a + b < -1 else k[2])


def towel_rail():
    """Полотенцесушитель: хромированная труба 32 мм змейкой, 45 на 70 см, отступает от стены на 8 см."""
    c = Canvas(32, 67)
    # Из чашки на стене труба выходит к нам: на экране это вниз
    for cx, cy in ((5, 5), (5, 41)):
        rosette(c, cx, cy, ROSETTE)
    pipe(c, [(5.5, 6.5), (5.5, 10.5), (26.5, 10.5), (26.5, 21.5), (8.5, 21.5), (8.5, 34.5), (26.5, 34.5), (26.5, 46.5), (5.5, 46.5), (5.5, 42.5)], 2.2, CHROME, 2, 6, 6, 6, 6, 6, 6, 2, has_caps=True)
    # Полотенце перекинуто через нижнюю перекладину. Задняя половина короче и темнее, выглядывает справа
    edge, dark, cloth, light, stripe = "2f3d49", "4a5a69", "66798a", "8b9caa", "cdc7bd"
    c.rect(22, 44, 25, 58, edge)
    c.rect(22, 45, 24, 57, dark)
    c.rect(23, 53, 24, 53, "a9a39a")
    # Передняя половина: левая часть полотна на пиксель ниже правой, граница идёт по складке
    for x in range(9, 23):
        drop = 1 if x < 16 else 0
        c.rect(x, 43, x, 62 + drop, edge)
        if 9 < x < 22:
            c.rect(x, 44, x, 61 + drop, cloth)
            c.rect(x, 44, x, 45 if x < 15 else 44, light)
            c.rect(x, 55 + drop, x, 56 + drop, stripe)
            c.rect(x, 58 + drop, x, 58 + drop, stripe)
    # Складки: от сгиба вниз, до полос
    c.rect(15, 47, 15, 54, dark)
    c.rect(16, 49, 16, 53, light)
    c.rect(12, 48, 12, 52, "56687a")
    c.rect(20, 46, 20, 53, "56687a")
    c.rect(21, 45, 21, 54, "56687a")
    cast_shadow(c, 2, 4)
    c.has_top = True
    c.save("towel_rail")


def telecom_box():
    """Ящик связи в подъезде 45 на 28 см, глубиной 16: дверца на замке, кабели входят сзади из стены."""
    w, depth, front_height = 29, 16, 18
    top = top_px(depth)
    up = 14
    c = Canvas(w + 2, up + top + front_height + 6)
    bottom = up + top + front_height + 1
    c.rect(3, up + top + 6, w + 1, bottom + 4, SHADOW)
    k = "4a463f", "79746b", "928d83", "aaa59a", "bab5aa", "c8c3b8"
    front = c.box(0, up, w - 1, depth, front_height, (k[5], k[5], k[3]), k[0])
    door(c, 2, front + 1, w - 3, bottom - 2, k)
    c.rect(1, bottom - 1, w - 2, bottom - 1, k[2])
    louvre(c, 5, 12, front + 11, 1, k)
    # Наклейка оператора
    c.rect(5, front + 5, 13, front + 9, "d0cbc0")
    c.rect(5, front + 5, 13, front + 6, "4d6b86")
    c.rect(6, front + 8, 10, front + 8, "85827a")
    lock(c, w - 9, front + 6, k)
    # Кабель в белой трубке выходит из стены через чашку и у самой стены входит в крышку
    for y in range(4, up):
        for x in range(19, 25):
            if c.im.getpixel((x, y))[3] == 0:
                c.dot(x, y, SHADOW)
    c.rect(22, up + 1, 23, up + 3, k[3])
    rosette(c, 18, 4, (k[0], k[2], "b2ada3", "d3cec4"))
    c.rect(16, 5, 20, up + 1, "79746b")
    c.rect(17, 4, 19, up + 1, "cbc6bc")
    c.rect(17, 4, 17, up + 1, "e2ded4")
    c.rect(19, 5, 19, up + 1, "a9a39a")
    c.rect(14, up, 22, up + 3, k[0], 1)
    c.rect(15, up + 1, 21, up + 2, k[2])
    c.rect(15, up + 1, 20, up + 1, k[4])
    c.save("telecom_box")


def gas_meter():
    """Мембранный счётчик газа 28 на 24 см, глубиной 17: две гайки сверху, пояс по корпусу, слева на трубе кран."""
    c = Canvas(32, 53)
    k = "4e4a44", "8d8880", "a9a39a", "bdb7ad", "cdc7bd", "d6d1c7"
    x0, x1, y0, depth = 7, 24, 21, 17
    front = c.box(x0, y0, x1, depth, 18, (k[5], k[5], k[3]), k[0])
    bottom = front + 16
    # Подвод и отвод выходят из стены через чашки. Гайки стоят посреди крышки, под ними тень
    foot = y0 + 5
    for x, points in ((11, [(11.5, 5.5), (11.5, foot)]), (19, [(27.5, 5.5), (27.5, 9.5), (19.5, 9.5), (19.5, foot)])):
        c.rect(x - 1, foot + 3, x + 4, foot + 4, k[2])
        rosette(c, int(points[0][0]), 4, ROSETTE)
        pipe(c, points, 2.2, YELLOW, 2, 4, has_caps=True)
        c.rect(x - 3, foot - 1, x + 3, foot + 3, "3a3122", 1)
        c.rect(x - 2, foot, x + 2, foot + 2, "a08a4e")
        c.rect(x - 2, foot, x, foot + 2, "d3b573")
    # Углы штампованного корпуса скруглены
    for x, y in ((x0, y0), (x1, y0), (x0, bottom + 1), (x1, bottom + 1)):
        c.dot(x, y, (0, 0, 0, 0))
    for x in (x0 + 1, x1 - 1):
        c.dot(x, y0 + 1, k[0])
        c.dot(x, bottom, k[0])
    # Пояс, которым стянуты половины корпуса, выступает по бокам
    c.rect(x1 - 1, front, x1 - 1, bottom - 1, k[2])
    c.rect(x0 - 1, front + 8, x1 + 1, front + 10, k[0])
    c.rect(x0, front + 8, x1, front + 8, k[5])
    c.rect(x0, front + 9, x1, front + 9, k[2])
    c.rect(x0 + 1, front + 11, x1 - 1, front + 11, k[1])
    c.rect(x0 + 2, bottom, x1 - 2, bottom, k[2])
    # Табло: белые цифры на чёрных барабанчиках, последний красный
    c.framed(x0 + 2, front + 1, x1 - 3, front + 6, "dedad0", k[1])
    c.rect(x0 + 3, front + 2, x1 - 4, front + 4, "2c2e31")
    c.rect(x1 - 6, front + 2, x1 - 4, front + 4, "a8473d")
    for x in range(x0 + 4, x1 - 4, 2):
        c.dot(x, front + 3, "dedad0")
    # Шаровой кран на подводе: бочонок, поверх него рычажок вдоль трубы — газ открыт
    c.rect(7, 13, 15, 19, "3a3122", 1)
    c.rect(8, 14, 14, 18, "a08a4e", 1)
    c.rect(8, 14, 10, 17, "d3b573", 1)
    c.rect(10, 12, 13, 20, "5f2722")
    c.rect(11, 13, 12, 19, "a8473d")
    c.rect(11, 13, 11, 18, "c96a5c")
    cast_shadow(c, 2, 4)
    c.save("gas_meter")


def heat_point_door():
    """Дверь теплового пункта 1 на 2 м: утеплённое полотно с двумя выштамповками, табличка, засов с висячим замком."""
    k = tones("5b6a5e")
    c = Canvas(64, 128)
    c.rect(0, 0, 63, 127, k[0])
    c.rect(1, 1, 62, 127, k[2])
    c.rect(1, 1, 62, 1, k[4])
    c.rect(1, 1, 1, 125, k[3])
    leaf(c, 5, 58, 5, 125, k)
    for y in (16, 58, 100):
        hinge(c, 3, y, k)
    # Полотно глубже коробки: перекладина бросает на него тень
    c.rect(6, 6, 57, 7, k[1])
    c.rect(6, 8, 57, 8, k[2])
    for y in (16, 58, 100):
        c.rect(3, y + 5, 7, y + 5, k[0])
    # Табличка на четырёх заклёпках
    c.rect(11, 23, 54, 46, k[1])
    c.rect(9, 21, 53, 45, "d6d1c7")
    c.rect(9, 45, 53, 45, "a39d92")
    c.rect(9, 21, 53, 22, "a8473d")
    c.rect(9, 43, 53, 44, "a8473d")
    write_wide(c, 11, 27, "ТЕПЛОВОЙ", "8e3a31")
    c.path([(48, 24), (49, 25), (50, 25), (51, 24)], "8e3a31")
    write_wide(c, 18, 35, "ПУНКТ", "8e3a31")
    # Решётка внизу: в пункте жарко и сыро
    c.rect(18, 86, 45, 107, k[0])
    c.rect(19, 87, 45, 107, k[4])
    c.rect(19, 87, 44, 106, k[1])
    for y in range(88, 106, 4):
        c.rect(19, y, 44, y, k[5])
        c.rect(19, y + 1, 44, y + 1, k[3])
        c.rect(19, y + 2, 44, y + 2, k[0])
    # Скоба-ручка
    c.rect(50, 74, 53, 85, k[1])
    c.rect(49, 73, 52, 84, "2d2f33")
    c.rect(50, 74, 51, 83, "a3a5a6")
    c.rect(51, 74, 51, 83, "7f8387")
    # Накладка: основание с болтами на полотне, прорезью надета на проушину коробки, в проушине замок
    c.framed(41, 56, 61, 61, "7f8387", "2d2f33")
    c.rect(42, 57, 60, 57, "a3a5a6")
    c.rect(41, 62, 61, 62, k[1])
    c.rect(47, 57, 47, 60, "2d2f33")
    c.rect(44, 57, 44, 57, "2d2f33")
    c.rect(44, 60, 44, 60, "2d2f33")
    c.rect(55, 57, 60, 60, "2d2f33")
    c.rect(56, 58, 59, 64, "9a9d9f")
    c.rect(57, 59, 58, 64, "2d2f33")
    c.framed(54, 63, 61, 70, "8f7a45", "2f2718")
    c.rect(55, 64, 60, 64, "b39c62")
    c.rect(57, 66, 58, 68, "2f2718")
    # Порог: верх уголка вытерт ногами
    c.rect(1, 124, 62, 124, k[0])
    c.rect(1, 125, 62, 125, "7f8387")
    c.rect(17, 125, 46, 125, "8f9295")
    c.rect(21, 125, 42, 125, "a3a5a6")
    c.rect(0, 126, 63, 127, k[0])
    fit_opening(c, "heat_point_door")


# ---------- Тепловой пункт: собирается телами ----------

def rod_x(cd, ch, r, x0, x1):
    """Круглое тело вдоль экрана: труба, фланец."""
    return lambda x, h, d: np.maximum(np.hypot(h - ch, d - cd) - r, np.maximum(x0 - x, x - x1))


PAINT_BLUE, PAINT_GREEN, CAST = tones("44607f"), tones("4d705f"), tones("6c7074")
FRAME = tones("565a60")
CABLE = "1c1c1f", "26262a", "2f2f33", "3a3a3e", "45454b", "4d4d53"
STEEL_PLATES = "3a3c3f", "6b6f73", "85898c", "a0a3a4", "b4b6b5", "c4c5c2"
RED_PIPE, BLUE_PIPE, RED_HANDLE = tones("85534a"), tones("5c7688"), tones("a8473d")


def on_front(rule):
    """Рисунок только на передней грани тела."""
    return picker(lambda x, h, d, n: [(where & (n[2] < -0.6), k) for where, k in rule(np.floor(x), np.floor(h))])


def base_frame(s, x0, x1, near, far, *cross):
    """Рама из швеллера на полу."""
    for d in (near, far - 6):
        s.add(box(x0, x1, 0, 6, d, d + 6), FRAME, 0, merge="frame")
    for x in cross:
        s.add(box(x, x + 6, 0, 6, near + 6, far - 6), FRAME, 0, merge="frame")


def butterfly_x(s, x, cd, ch, r, a, b):
    """Поворотный затвор на трубе вдоль экрана: диск между двумя фланцами, сверху шейка и красная ручка от a до b вдоль трубы, открыто."""
    s.add(rod_x(cd, ch, r + 2.5, x, x + 2.6), CAST, 0.2)
    s.add(rod_x(cd, ch, r + 1.6, x + 2.6, x + 5.4), CAST, -0.8)
    s.add(rod_x(cd, ch, r + 2.5, x + 5.4, x + 8), CAST, 0.2)
    s.add(box(x + 2.5, x + 5.5, ch + r, ch + r + 7, cd - 1.5, cd + 1.5), CAST, 0.2)
    s.add(box(x + a, x + b, ch + r + 7, ch + r + 9, cd - 1.5, cd + 1.5), RED_HANDLE, 0.2)


def dial(s, x, foot, height, cd):
    """Манометр 14 см лицом к нам на латунной трубке."""
    y0 = foot + height
    s.add(post(x, cd, 1.5, foot, y0 - 4), tones("a08a4e"), 0.4)

    def face(x_at, y, d, n):
        front, far = n[2] < -0.6, np.hypot(x_at - x, y - y0)
        # Деления по дуге и стрелка
        around = np.arctan2(y - y0, x_at - x)
        scale = (far > 3.1) & (far < 4.4) & (np.abs(np.mod(around + 0.4, 1.05) - 0.5) < 0.17) & (y > y0 - 2)
        return [(front & (far < 4.4), "d9d6cc"), (front & scale, "85827a"), (front & (np.abs((x_at - x) - (y - y0)) < 0.8) & (y > y0 - 0.5) & (far < 3), "93403a")]
    s.add(rod_d(x, y0, 5.6, cd - 0.5, cd + 0.5), CAST, -1, picker(face))


def bolted(cx, cy, r, count=8):
    """Головки болтов по кругу фланца."""
    def rule(x, y):
        spots = [(cx + r * math.cos(math.tau * (i + 0.5) / count), cy + r * math.sin(math.tau * (i + 0.5) / count)) for i in range(count)]
        return [(np.hypot(x + 0.5 - a, y + 0.5 - b) < 1.05, "4b4e53") for a, b in spots]
    return on_front(rule)


def elbow(x, y, d, sign, r_flat, r_up, bend=9):
    """Гнутый отвод: от трубы вдоль экрана к стояку. Лежачая труба видна и сверху, поэтому её радиус меньше: на экране толщина одна."""
    parts = []
    for i in range(7):
        a, b = (math.pi / 2 * k / 7 for k in (i, i + 1))
        spot = lambda t: (x - sign * bend + sign * bend * math.sin(t), y - bend + bend * math.cos(t), d)
        parts.append(rod(spot(a), spot(b), r_flat + (r_up - r_flat) * i / 6))
    return union(*parts)


def lay_under(c, rects):
    """Тень на полу под рамой: прямая, вплотную к брусу. Овал под прямой рамой отрывает её от пола."""
    for x0, y0, x1, y1 in rects:
        for y in range(y0, y1 + 1):
            for x in range(x0, min(x1, c.im.width - 1) + 1):
                if c.im.getpixel((x, y))[3] < 255:
                    c.im.putpixel((x, y), SHADOW)


def outline_handles(c):
    """Красная ручка обведена со всех сторон, даже там, где касается соседней детали."""
    paint = {solids.color(k) for k in RED_HANDLE}
    source = c.im.copy()
    for y in range(1, c.im.height - 1):
        for x in range(1, c.im.width - 1):
            if source.getpixel((x, y)) in paint and any(source.getpixel((x + a, y + b)) not in paint for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                c.im.putpixel((x, y), solids.color(RED_HANDLE[0]))


def heat_exchanger():
    """Пластинчатый теплообменник на раме 2 на 1 м: стяжные плиты, между ними пакет пластин, спереди четыре патрубка с трубами."""
    w, h, ground = 128, 144, 137
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 18, 108, 15, 60, 18, 46, 74, 102)
    x0, x1, low, high, near, far = 43, 83, 6, 90, 20, 45

    def plates(x, y, d, n):
        return np.where((n[1] > 0.7) & (np.mod(np.floor(d * 0.87), 3) == 0), -3.0, 0.0)

    def face(x, y):
        # Шильдик посередине плиты
        inside = (x >= 57) & (x <= 68) & (y >= 44) & (y <= 57)
        # Под верхними трубами ровная полоса тени
        under = (y >= 53) & (y <= 58) & ((x <= 55) | (x >= 70))
        return [(under, "384f68"), (inside, "c9c7be"), (inside & (y >= 54), "a8473d"), (inside & (np.mod(y, 3) == 1) & (y < 53) & (x > 58) & (x < 67), "85827a")]
    s.add(box(x0 + 3, x1 - 3, low + 3, high - 4, near + 4, far), STEEL_PLATES, 0, plates)
    s.add(box(x0, x1, low, high, far, far + 4), PAINT_BLUE, 0)
    s.add(box(x0, x1, low, high, near, near + 4), PAINT_BLUE, 0, on_front(face))
    # Направляющая, на которой висят пластины, концами лежит в вырезах плит
    s.add(rod_d(63, high - 3, 2.6, near + 4, far + 5), STEEL_PLATES, 0)
    # Стяжные шпильки по бокам, спереди на них гайки
    for x in (x0 - 2, x1 + 2):
        for y in (36, 52, 66, 86):
            s.add(rod_d(x, y, 1.6, near - 5, far + 7), STEEL_PLATES, 0.2 if y == 86 else -1.6)
            s.add(rod_d(x, y, 3, near - 3, near), STEEL_PLATES, -0.4)
    r, flat, cd = 4.3, 3.4, 8
    for sign, k in ((-1, RED_PIPE), (1, BLUE_PIPE)):
        for y, inner, outer in ((76, 11, 55), (25, 11, 37)):
            port, end = 63 + sign * inner, 63 + sign * outer
            s.add(rod_d(port, y, 8.4, near - 3, near), STEEL_PLATES, -0.2, bolted(port, y, 6.6), casts=False)
            for body in (rod((port, y, near - 3), (port, y, cd + 2.8), r), rod((port, y, cd), (end - sign * 9, y, cd), flat), elbow(end, y, cd, sign, flat, r), drum(end, cd, r, 0, y - 6)):
                s.add(body, k, 0, merge=f"pipe{sign}{y}", seam=False, casts=False)
            s.add(drum(end, cd, 8, 0, 1.5), CAST, 0.4)
    butterfly_x(s, 24, cd, 76, 4, -7, 6)
    butterfly_x(s, 101, cd, 76, 4, 2, 14)
    # Манометр только на одной нитке
    dial(s, 94, 79, 12, cd)
    finish(c, s, None, back=80, skirt=10)
    # Стык отвода со стояком: столбцы трубы идут через него без перелома
    for end, seam, clean_row, last in ((8, 63, 76, 76), (118, 63, 76, 76), (26, 114, 121, 126), (100, 114, 121, 126)):
        for y in range(seam, last):
            for x in range(end - 4, end + 4):
                c.im.putpixel((x, y), c.im.getpixel((x, clean_row)))
    outline_handles(c)
    lay_under(c, [(21, 84, 111, 126)] + [(end - 5 + abs(k), 131 + k, end + 9 - abs(k), 131 + k) for end in (8, 26, 100, 118) for k in range(0, 6)])
    c.save("heat_exchanger")


def pump_group():
    """Два насоса на раме 2 на 1 м: спереди общий всасывающий коллектор, сзади напорный, между ними насосы с моторами вверх."""
    w, h, ground = 128, 116, 112
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 6, 122, 0, 62, 6, 116)
    pipe_h = 21
    for cd, k in ((9, BLUE_PIPE), (54, RED_PIPE)):
        s.add(rod_x(cd, pipe_h, 5, 5, 123), k, 0, merge=f"line{cd}")
        for x in (2, 122):
            s.add(rod_x(cd, pipe_h, 8, x, x + 4), CAST, 0.2)
        # Стойки с хомутами
        for x in (24, 61, 98) if cd == 9 else (61,):
            s.add(box(x, x + 6, 6, pipe_h - 4, cd - 2, cd + 2), FRAME, 0.2)
            s.add(rod_x(cd, pipe_h, 5.8, x + 1, x + 5), CAST, 0)
    butterfly_x(s, 11, 9, pipe_h, 5, -1, 9)
    butterfly_x(s, 110, 54, pipe_h, 5, 0, 10)
    dial(s, 113, pipe_h + 4, 13, 9)
    for cx, side in ((40, 1), (92, -1)):
        # Плита поперёк рамы, на ней насос
        s.add(box(cx - 17, cx + 17, 6, 8, 3, 50), FRAME, 0.5)
        s.add(rod_d(cx, pipe_h, 5, 9, 54), BLUE_PIPE, 0)
        for d in (16, 43):
            s.add(rod_d(cx, pipe_h, 9, d, d + 3), CAST, 0.2, bolted(cx, pipe_h, 7.2))
        # Улитка, над ней фонарь с муфтой, сверху мотор в рёбрах и крышка вентилятора
        s.add(drum(cx, 31, 13, 8, 28), PAINT_GREEN, -0.6)
        s.add(drum(cx, 31, 9, 28, 33), CAST, -1)
        s.add(drum(cx, 31, 15, 33, 36), PAINT_GREEN, 0.2)

        def fins(x, y, d, n, cx=cx):
            return np.where((np.abs(n[1]) < 0.5) & (np.mod(np.floor(x - cx), 3) == 0), -1.0, 0.0)

        def grille(x, y, d, n, cx=cx):
            top, far = n[1] > 0.7, np.hypot(x - cx, (d - 31) / 0.575)
            return np.where(top & ((np.abs(far - 9) < 0.95) | (np.abs(far - 4.5) < 0.95)), -2.0, 0.0)
        s.add(drum(cx, 31, 13, 36, 60), PAINT_GREEN, 0, fins)
        s.add(drum(cx, 31, 14, 60, 68), PAINT_GREEN, 0.2, grille)
        # Клеммная коробка, из неё кабель к раме
        x0, x1 = sorted((cx + side * 6, cx + side * 15))
        s.add(box(x0, x1, 46, 55, 18, 23), PAINT_GREEN, 0.6)
        s.add(rod((cx + side * 14, 46, 20), (cx + side * 14, 8, 20), 1), CABLE, 0, seam=False, casts=False)
    finish(c, s, None, back=80, skirt=10)
    outline_handles(c)
    lay_under(c, [(9, 58, 125, 114)])
    c.save("pump_group")


ITEMS = {"floor_board": floor_board, "main_board": main_board, "heat_node": heat_node, "towel_rail": towel_rail, "gas_meter": gas_meter, "telecom_box": telecom_box, "heat_point_door": heat_point_door, "heat_exchanger": heat_exchanger, "pump_group": pump_group}


if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()

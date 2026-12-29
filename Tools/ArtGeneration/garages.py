"""Гаражи и трансформаторная будка: ворота, железная дверь, бетонный пол. Запуск из корня: python Tools/ArtGeneration/garages.py

Ворота стоят в проёме, как и все двери, поэтому видна только их передняя сторона."""
import math
import os
import random
import numpy as np
import draw
from courtyard import finish, shade, tones
from draw import SHADOW, Canvas
from solids import Scene, box
from street import RUST, rust_strips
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


def booth_paint(base):
    """Краска подстанции: верх приглушён, чтобы большая плита не светилась в тёмной будке, перед темнее верха, как у готовых шкафов."""
    return tuple(shade(base, k) for k in (0.4, 0.58, 0.7, 0.83, 1.06, 1.17))


def bolts(c, k, y, *columns):
    """Головки болтов 2×2: свет сверху, тень справа снизу."""
    for x in columns:
        c.rect(x, y, x + 2, y + 2, k[3])
        c.rect(x, y, x + 1, y + 1, k[1])
        c.rect(x, y, x + 1, y, k[5])


def voltage_sign(c, cx, top, rows=19):
    """Жёлтый треугольник с молнией. cx — левый из двух средних столбцов."""
    for i in range(rows):
        reach = i * 10 // (rows - 1)
        c.rect(cx - reach, top + i, cx + 1 + reach, top + i, "26241d")
        if 2 < i < rows - 2:
            c.rect(cx - reach + 2, top + i, cx + reach - 1, top + i, "c0a03c")
    for i, (a, b) in enumerate(((1, 1), (1, 1), (0, 1), (0, 0), (-1, 2), (1, 2), (1, 1), (0, 1), (0, 0))):
        c.rect(cx + a, top + rows - 13 + i, cx + b, top + rows - 13 + i, "26241d")


def square_meter(c, x, y, needle):
    """Щитовой прибор: квадратный корпус, дуга шкалы, стрелка от нижнего края. needle — точки стрелки."""
    c.framed(x, y, x + 14, y + 13, "c4bfae", "26282a")
    c.rect(x + 1, y + 1, x + 13, y + 1, "a29d8e")
    c.path([(x + 3, y + 6), (x + 5, y + 4), (x + 9, y + 4), (x + 11, y + 6)], "6d6a60")
    c.rect(x + 1, y + 10, x + 13, y + 12, "3f4346")
    c.path([(x + a, y + b) for a, b in needle], "7a2f28")


def rust_patch(c, x, bottom, heights, paint):
    """Ржавчина от нижней кромки внутрь листа: столбики разной высоты, верх каждого переходит в краску."""
    for i, high in enumerate(heights):
        c.rect(x + i, bottom - high + 1, x + i, bottom, RUST)
        c.dot(x + i, bottom - high + 1, between(RUST, paint))


def roof_cable(c, cx, foot, top, k):
    """Чёрный кабель: выходит из крыши через сальник с гайкой и ложится к стене. cx — левый из двух средних столбцов."""
    c.rect(cx - 6, foot - 4, cx + 7, foot + 2, k[0], 2)
    c.rect(cx - 5, foot - 4, cx + 6, foot + 1, k[5], 2)
    c.framed(cx - 4, foot - 7, cx + 5, foot - 1, "85878a", "2f3134", 1)
    c.rect(cx - 3, foot - 6, cx, foot - 6, "a3a5a6")
    c.rect(cx + 3, foot - 6, cx + 4, foot - 2, "66686b")
    c.rect(cx + 4, top + 6, cx + 5, foot - 8, k[3])
    c.rect(cx - 2, top, cx + 3, foot - 7, "1c1c1f")
    c.rect(cx - 1, top, cx + 2, foot - 8, "3a3a3e")
    c.rect(cx - 1, top, cx - 1, foot - 8, "56565c")
    c.rect(cx + 2, top, cx + 2, foot - 8, "2a2a2e")
    c.rect(cx - 1, top, cx + 2, top + 1, "2a2a2e")


def on_roof(c, k, x0, x1, row, height, back):
    """Кабельный ящик стоит на крышке у заднего края: row — нижняя строка его переда, back — строка заднего края крышки.
    Бока ящика ровные и там, где за ними крышка, тень прижата к низу, по углам болты."""
    c.rect(x0 - 1, back + 1, x0 - 1, row, k[4])
    c.rect(x1 + 1, back + 1, x1 + 1, row - 2, k[3])
    c.rect(x1 + 1, row - 1, x1 + 1, row, k[4])
    for x in (x0, x1):
        c.rect(x, back, x, row, k[0])
    c.rect(x0, row, x1, row, k[0])
    c.rect(x0 + 2, row, x1 + 3, row + 1, k[3])
    c.rect(x0, row - 1, x1, row - 1, k[0])
    for x in (x0 + 2, x1 - 3):
        c.rect(x, row - height + 3, x + 1, row - height + 4, "34312e")
        c.rect(x, row - height + 3, x + 1, row - height + 3, "85807a")


def transformer_cabinet():
    """Железный шкаф подстанции 1,5 × 0,9 м, высотой 1,8 м: слева приборы и привод рубильника, справа знак и жалюзи.
    На крыше шов двух листов, болты и два кабеля, входящие в ящик у заднего края."""
    c, s = Canvas(3 * CELL, 179), Scene(3 * CELL, 179, 173)
    k, deep, tall = booth_paint("78806f"), 57, 113
    s.add(box(6, 89, 0, 6, 5, deep), tones("4b4844"), -0.6)
    s.add(box(4, 91, 6, tall - 6, 2, deep), k)
    s.add(box(2, 93, tall - 6, tall, 0, deep), k)
    s.add(box(51, 87, tall, tall + 10, deep - 9, deep), tones("5a5650"))
    finish(c, s, None, back=70, skirt=10)
    # Крыша: шов листов, болты по передней кромке, кабели от сальников к плите в стене
    c.rect(46, 12, 46, 58, k[3])
    c.rect(47, 12, 47, 58, k[5])
    bolts(c, k, 54, 7, 23, 39, 52, 69, 86)
    on_roof(c, k, 51, 86, 19, 10, 10)
    # Косая тень сальников, пока самих их ещё нет
    for cx in (60, 76):
        for row, end in ((42, 10), (43, 9), (44, 8)):
            c.rect(cx + 5, row, cx + end, row, k[3])
    for cx in (60, 76):
        c.rect(cx - 4, 12, cx + 5, 17, "2a2826", 1)
        roof_cable(c, cx, 42, 15, k)
    # Сколы краски на кромке крыши
    c.rect(17, 59, 20, 60, k[2])
    c.rect(75, 59, 77, 59, k[2])
    # Тень под свесом крыши
    c.rect(5, 69, 89, 69, k[1])
    # Дверцы: свет на кромке слабее, чем на крыше
    d = k[:4] + (shade("78806f", 0.92), shade("78806f", 1.02))
    for x0, x1 in ((8, 45), (49, 87)):
        leaf(c, x0, x1, 70, 160, d)
        c.rect(x0 + 2, 156, x1 - 2, 157, shade("78806f", 0.77))
    for y in (78, 144):
        c.framed(6, y, 8, y + 8, k[4], k[0])
        c.framed(87, y, 89, y + 8, k[4], k[0])
    square_meter(c, 11, 77, ((7, 9), (5, 7), (4, 5)))
    square_meter(c, 28, 77, ((7, 9), (9, 7), (10, 6)))
    for x, tone in ((14, "8a3a30"), (24, "4f6b45"), (34, "4a4d48")):
        c.framed(x, 97, x + 4, 101, tone, "26282a")
    # Привод рубильника: пластина и рычаг в нижнем положении
    c.framed(18, 111, 32, 137, k[2], k[0])
    c.framed(21, 114, 29, 121, "85878a", "2a2c30")
    c.framed(23, 119, 27, 134, "8a3a30", "35201d")
    c.rect(24, 120, 24, 132, "a8574b")
    voltage_sign(c, 67, 77)
    for i in range(5):
        c.rect(56, 134 + i * 4, 79, 134 + i * 4, k[0])
        c.rect(56, 135 + i * 4, 79, 135 + i * 4, d[5])
    for x in (40, 52):
        c.framed(x, 108, x + 2, 119, "a3a5a6", k[0])
    rust_patch(c, 10, 159, (3, 3, 2, 2, 1, 1), "646a5c")
    # Потёк из-под нижней петли
    c.rect(88, 154, 89, 158, between(RUST, "646a5c"))
    c.rect(88, 153, 88, 156, RUST)
    c.save("transformer_cabinet")


def insulator(c, cx, bottom, k, lid):
    """Фарфоровый проходной изолятор на овальном фланце: три юбки, сверху стальной колпачок. cx — левый из двух средних столбцов."""
    c.rect(cx - 6, bottom - 3, cx + 7, bottom + 2, lid[0], 2)
    c.rect(cx - 5, bottom - 3, cx + 6, bottom + 1, lid[5], 2)
    c.rect(cx - 3, bottom - 17, cx + 4, bottom - 1, k[0])
    c.rect(cx - 2, bottom - 17, cx + 3, bottom - 1, k[2])
    for y in (bottom - 15, bottom - 10, bottom - 5):
        c.rect(cx - 5, y, cx + 6, y + 4, k[0], 2)
        c.rect(cx - 5, y, cx + 6, y + 2, k[0])
        c.rect(cx - 4, y, cx + 5, y + 2, k[3])
        c.rect(cx - 3, y + 3, cx + 4, y + 3, k[2])
        c.rect(cx - 4, y, cx + 2, y + 1, k[4])
        c.rect(cx - 3, y, cx - 1, y, k[5])
        c.rect(cx + 3, y, cx + 5, y + 2, k[2])
    c.framed(cx - 3, bottom - 20, cx + 4, bottom - 16, "85878a", "2f3134")
    c.rect(cx - 2, bottom - 19, cx + 1, bottom - 19, "a3a5a6")


def oil_tank(c, k, cx, back, front):
    """Бачок-расширитель лежит вглубь на двух лапах: back и front — строки центров дальнего и ближнего днища."""
    def is_in(x, y):
        side = abs(x + 0.5 - cx)
        return side < 11 and (back <= y <= front or math.hypot(side, y + 0.5 - (back if y < back else front)) < 11)

    # Тень на крышке справа и под брюхом
    for y in range(back + 12, front + 14):
        c.rect(cx + 11, y, cx + 14 - max(0, y - front - 10), y, k[3])
    c.rect(cx - 7, front + 8, cx + 10, front + 13, k[2])
    for x in (cx - 9, cx + 4):
        c.framed(x, front + 6, x + 5, front + 14, k[3], k[0])
        c.rect(x + 1, front + 12, x + 4, front + 12, k[4])
    for y in range(back - 12, front + 12):
        for x in range(cx - 11, cx + 11):
            if not is_in(x, y):
                continue
            far = math.hypot(x + 0.5 - cx, y + 0.5 - front)
            if not all(is_in(x + i, y + j) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))) or 10.5 < far < 11.4 and y < front:
                tone = k[0]
            elif far <= 10.5:
                tone = (k[5] if y < front - 3 and x < cx + 4 else k[4] if y < front + 2 else k[2]) if far > 9 else k[1] if far > 8.1 else k[3]
            else:
                tone = k[4] if cx - 8 <= x < cx + 5 else k[3]
                # Шов обечайки повторяет круг днища
                seam = math.hypot(x + 0.5 - cx, y + 0.5 - (back + 12))
                if y < back + 8 and 10.4 < seam < 11.4:
                    tone = k[2]
                elif y < back + 8 and 11.4 <= seam < 12.3 and x < cx + 5:
                    tone = k[5]
            c.dot(x, y, tone)
    # Масломерное стекло на днище
    c.framed(cx - 2, front - 6, cx + 1, front + 5, "a3a5a0", k[0])
    c.rect(cx - 1, front, cx, front + 4, "8c7a3e")


def transformer_power():
    """Силовой трансформатор 1,5 × 0,9 м в баке с рёбрами: на крышке три высоковольтных изолятора, от них шины в цветах фаз
    уходят в кабельный ящик у заднего края крышки, справа бачок-расширитель для масла. Приборов нет."""
    c, s = Canvas(3 * CELL, 179), Scene(3 * CELL, 179, 173)
    k, deep, lid = booth_paint("6f7674"), 57, 94
    for x in (13, 73):
        s.add(box(x, x + 9, 0, 8, 2, deep), tones("4b4d50"), -0.4)
    s.add(box(6, 89, 8, lid - 4, 9, deep), k)
    for i in range(7):
        s.add(box(9 + i * 12, 14 + i * 12, 16, 58, 1, 9), k, 0.2)
    # Стяжная планка поперёк рёбер
    s.add(box(7, 88, 30, 34, -1, 1), k, 0.2)
    s.add(box(2, 93, lid - 4, lid, 5, deep), k)
    s.add(box(6, 58, lid, lid + 13, deep - 9, deep), tones("5a5650"))
    finish(c, s, None, back=70, skirt=10)
    oil_tank(c, k, 76, 24, 46)
    on_roof(c, k, 6, 57, 38, 13, 29)
    for cx, phase in ((16, "8c7a3e"), (32, "4a6142"), (48, "74403a")):
        # Втулка, из неё шина к изолятору
        c.rect(cx - 4, 29, cx + 5, 34, "2a2826", 1)
        c.rect(cx - 3, 29, cx + 4, 29, "85807a")
        c.rect(cx - 2, 32, cx + 3, 40, "2a2826")
        p = tones(phase)
        c.rect(cx - 1, 32, cx + 2, 40, p[3])
        c.rect(cx - 1, 32, cx - 1, 40, p[5])
        c.rect(cx + 2, 32, cx + 2, 40, p[1])
        c.rect(cx - 1, 32, cx + 2, 33, p[1])
        # Косая тень на крышке
        for row, end in ((58, 11), (59, 10), (60, 8)):
            c.rect(cx + 5, row, cx + end, row, k[3])
        insulator(c, cx, 59, tones("7a5445"), k)
    bolts(c, k, 69, 6, 22, 38, 54, 70, 86)
    c.rect(38, 72, 39, 74, between(RUST, "767d7b"))
    # Тень под крышкой, знак, заводская табличка
    c.rect(7, 82, 87, 83, k[1])
    voltage_sign(c, 24, 85, 18)
    c.framed(62, 88, 79, 98, "a3a5a0", k[0])
    for y, end in ((91, 76), (93, 73), (95, 75)):
        c.rect(65, y, end, y, k[2])
    # У ребра светлая левая грань и тёмная правая, пазы между рёбрами в тени, у дна темнее
    for x in range(9, 82, 12):
        for y0, y1 in ((114, 136), (145, 155)):
            c.rect(x, y0, x, y1, k[4])
            c.rect(x + 4, y0, x + 4, y1, k[2])
            if x < 81:
                c.rect(x + 6, y0, x + 10, y1, k[2])
        if x < 81:
            c.rect(x + 6, 112, x + 8, 112, k[2])
            c.rect(x + 6, 113, x + 9, 113, k[2])
            c.rect(x + 6, 153, x + 10, 155, k[1])
    # Краска вытерта на двух рёбрах
    c.rect(22, 126, 23, 130, k[4])
    c.rect(58, 118, 59, 121, k[4])
    # Масло из-под среднего изолятора
    oil = shade("6f7674", 0.88)
    for x0, y0, x1, y1 in ((33, 62, 36, 64), (34, 65, 36, 67), (34, 68, 35, 69)):
        c.rect(x0, y0, x1, y1, oil)
    # Скол на юбке среднего изолятора
    c.rect(35, 49, 37, 50, "b59a88")
    # Катки: под дном скоба, в ней широкое железное колесо с осью
    for x in (13, 73):
        c.rect(x - 1, 157, x + 9, 172, (0, 0, 0, 0))
        c.rect(x - 1, 157, x + 11, 172, SHADOW)
        c.rect(x - 1, 159, x + 9, 171, "1c1c1f", 2)
        c.rect(x, 160, x + 8, 170, "2f3136", 2)
        c.rect(x + 1, 163, x + 2, 168, "4b4f57")
        c.rect(x + 8, 163, x + 8, 168, "26272b")
        c.framed(x - 1, 157, x + 9, 161, k[3], k[0])
        c.rect(x, 158, x + 8, 158, k[1])
        c.rect(x + 3, 165, x + 5, 166, k[3])
    # Скол на торце ребра, потёк от планки
    c.rect(35, 112, 37, 113, k[1])
    c.rect(60, 145, 60, 152, between(RUST, "5c6260"))
    # Ржавчина на низу ребра
    rust_patch(c, 82, 155, (5, 4, 2), "5c6260")
    c.rect(6, 156, 88, 156, k[0])
    # Между краем бака и крайними рёбрами щели нет
    for y0, y1 in ((114, 136), (145, 155)):
        c.rect(7, y0, 7, y1, k[2])
        c.rect(87, y0, 87, y1, k[2])
    # Труба от бачка к крышке: масло в баке и в бачке одно
    c.framed(60, 50, 65, 53, k[3], k[0])
    c.rect(61, 51, 65, 51, k[4])
    c.framed(58, 48, 61, 55, k[4], k[0])
    c.rect(59, 54, 60, 54, k[3])
    c.save("transformer_power")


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
    transformer_power()
    concrete_floor()

"""Оборудование и вещи подвала: тепловой узел, насосы, водомер, приямок, стеллажи, ларь, хлам, светильник.

Запуск из корня: python Tools/ArtGeneration/basement_items.py [имя ...]. Собирается телами, см. solids.py."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
import solids
from basement import OLD_WOOD, OUT
from courtyard import FLAT, drum, finish, picker, rod, tones
from draw import SHADOW, Canvas
from market import POTATO, pile
from networks_indoor import (BLUE_PIPE, CAST, FRAME, PAINT_GREEN, RED_HANDLE, RED_PIPE, base_frame, bolted, butterfly_x, dial, lay_under,
                             outline_handles, rod_x)
from solids import DEPTH, Scene, box, post, rod_d, union
from yard import CELL, shade

BRASS = tones("a08a4e")
STEEL = tones("9a9d9f")
FLOOR = 4      # строк под полом: там тень


def wheel(cx, h, cd, r=8.5, thick=1.7):
    """Штурвал плашмя: обод эллипсом и одна спица поперёк."""
    return union(lambda x, y, d: np.hypot(np.hypot(x - cx, (d - cd) / FLAT) - r, y - h) - thick,
                 box(cx - r, cx + r, h - 1, h + 1, cd - 1, cd + 1), post(cx, cd, 2.2, h - 2, h + 2))


def gate_valve(s, x, cd, ch, r, stem=11, size=8.5):
    """Задвижка на трубе вдоль экрана: корпус между фланцами, крышка, шток, штурвал. x — середина."""
    for at in (x - 8, x + 5):
        s.add(rod_x(cd, ch, r + 3, at, at + 3), CAST, 0.2)
    s.add(rod_x(cd, ch, r + 1.6, x - 5, x + 5), CAST, -0.5)
    top = ch + r + 7
    s.add(box(x - 4, x + 4, ch, top, cd - 4, cd + 4), CAST, 0)
    s.add(box(x - 5.5, x + 5.5, top, top + 2.5, cd - 5, cd + 5), CAST, 0.3)
    s.add(post(x, cd, 1.5, top + 2, top + stem), STEEL, 0.5)
    s.add(wheel(x, top + stem, cd, size), RED_HANDLE, 0.2)


def pipe_up(s, name, k, cd, r, low, ends, tops, bend=9):
    """Труба вдоль экрана, концы плавно уходят вверх к патрубкам с фланцем. tops — строки верха фланцев от низа footprint, None — конец прямой.
    Лежачая труба видна и сверху, поэтому её радиус меньше: на экране толщина одна."""
    flat = r * 0.8
    x0, x1 = ends
    s.add(rod_x(cd, low, flat, x0 + bend * bool(tops[0]), x1 - bend * bool(tops[1])), k, 0, merge=name, seam=False)
    for x, sign, top in ((x0, 1, tops[0]), (x1, -1, tops[1])):
        if top is None:
            continue
        parts = []
        for i in range(7):
            spot = lambda t: (x + sign * bend * (1 - math.sin(t)), low + bend * (1 - math.cos(t)), cd)
            parts.append(rod(spot(math.pi / 2 * i / 7), spot(math.pi / 2 * (i + 1) / 7), flat + (r - flat) * i / 6))
        s.add(union(*parts), k, 0, merge=name, seam=False)
        high = top - 1 - DEPTH * cd - r * 0.6
        s.add(drum(x, cd, r, low + bend, high - 2), k, 0, merge=name, seam=False)
        s.add(drum(x, cd, r + 2.5, high - 3, high), CAST, 0.3)


def thermometer(s, x, foot, cd):
    """Спиртовой термометр в оправе на трубе."""
    s.add(box(x - 2, x + 2, foot, foot + 5, cd - 1.5, cd + 1.5), BRASS, 0)
    s.add(box(x - 2.5, x + 2.5, foot + 5, foot + 17, cd - 1.5, cd + 1.5), BRASS, 0.2,
          picker(lambda px, h, d, n: [((n[2] < -0.6) & (np.abs(px - x) < 1), "dcdad2"), ((n[2] < -0.6) & (np.abs(px - x) < 1) & (h < foot + 12), "93403a")]))


def heat_substation():
    """Узел ввода тепла 2,5 на 1 м: подача спереди с грязевиком, обратка сзади выше, задвижки, манометры и термометры.

    Патрубки подачи x = 24 и 112, обратки 48 и 136, верх в 112 px: сюда приходят трубы подвала."""
    w, h = 5 * CELL, 150
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 10, 152, 4, 54, 10, 61, 146)
    r, front, back, low, high = 6, 14, 42, 26, 50
    # Стойки с хомутами
    for x in (80,):
        s.add(box(x, x + 6, 0, low - 4, front - 2, front + 2), FRAME, 0.2)
        s.add(rod_x(front, low, r, x + 1, x + 5), CAST, 0)
    for x in (54, 122):
        s.add(box(x, x + 6, 6, high - 4, back + 6, back + 10), FRAME, 0.2)
    pipe_up(s, "supply", RED_PIPE, front, r, low, (24, 112), (112, 112))
    pipe_up(s, "return", BLUE_PIPE, back, r, high, (48, 136), (112, 112))
    # Грязевик: бочка с глухой крышкой на болтах, стоит на поперечине рамы
    s.add(drum(64, front, 11.5, 6, 42), RED_PIPE, -0.2)
    s.add(drum(64, front, 14, 40, 43), CAST, 0)
    s.add(drum(64, front, 14, 43, 46), CAST, 0.3)
    gate_valve(s, 41, front, low, 5, 12)
    gate_valve(s, 97, front, low, 5, 12)
    gate_valve(s, 74, back, high, 5, 12)
    dial(s, 83, low + 4, 13, front - 1)
    dial(s, 91, high + 4, 13, back)
    thermometer(s, 101, high + 3, back)
    finish(c, s, None, back=80, skirt=10)
    outline_handles(c)
    lay_under(c, [(13, h - 48, 155, h - 2)])
    c.save("heat_substation")


def water_pump():
    """Насосная установка 1,5 на 1 м: два вертикальных насоса на раме, красный бак, спереди коллектор. Патрубки x = 14 и 82, верх в 72 px."""
    w, h = 3 * CELL, 112
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 4, 92, 2, 54, 4, 86)
    low, front, back, r = 16, 8, 38, 3.5
    pipe_up(s, "out", BLUE_PIPE, back, r, 20, (30, 82), (None, 72), 6)
    pipe_up(s, "in", BLUE_PIPE, front, r, low, (14, 60), (72, None), 6)
    s.add(rod_x(front, low, r + 2, 60, 63), CAST, 0.2)
    for cx in (34, 54):
        s.add(box(cx - 9, cx + 9, 6, 9, 14, 36), FRAME, 0.4)
        s.add(rod_d(cx, low, r, front, 24), BLUE_PIPE, 0, seam=False)
        s.add(drum(cx, 25, 8.5, 9, 20), CAST, 0)
        s.add(drum(cx, 25, 6.5, 20, 44), STEEL, 0.2)
        s.add(drum(cx, 25, 8.5, 44, 47), CAST, 0.2)
        fins = lambda x, y, d, n, cx=cx: np.where((np.abs(n[1]) < 0.5) & (np.mod(np.floor(x - cx), 3) == 0), -1.0, 0.0)
        s.add(drum(cx, 25, 7.5, 47, 61), PAINT_GREEN, 0, fins)
        s.add(drum(cx, 25, 8.5, 61, 65), PAINT_GREEN, 0.3)
    # Расширительный бак на ножках
    for x in (72, 86):
        s.add(box(x, x + 3, 6, 12, 12, 15), CAST, -0.4)
    s.add(drum(80, 16, 11, 11, 32), tones("93443a"), 0)
    s.add(drum(80, 16, 11.8, 20, 22), tones("93443a"), -0.4)
    s.add(drum(80, 16, 11, 32, 36, 6), tones("93443a"), 0.2)
    finish(c, s, None, back=80, skirt=10)
    outline_handles(c)
    lay_under(c, [(7, h - 48, 94, h - 2)])
    c.save("water_pump")


def water_meter_node():
    """Водомерный узел 1,5 м на двух стойках: кран, фильтр, счётчик, кран. Патрубки x = 10 и 86, верх в 56 px."""
    w, h = 3 * CELL, 64
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    low, cd, r = 24, 13, 3.5
    pipe_up(s, "pipe", BLUE_PIPE, cd, r, low, (10, 86), (56, 56), 6)
    for x in (31, 67):
        s.add(box(x - 2, x + 2, 0, low - 3, cd - 2, cd + 2), FRAME, 0.2)
        s.add(box(x - 5, x + 5, 0, 2, cd - 6, cd + 6), FRAME, 0.4)
        s.add(rod_x(cd, low, r + 1.3, x - 2, x + 2), CAST, 0)
    for x in (22, 75):
        s.add(rod_x(cd, low, r + 1.8, x - 4, x + 4), BRASS, 0)
        s.add(box(x - 1.5, x + 1.5, low + r, low + r + 6, cd - 1.5, cd + 1.5), BRASS, 0.3)
        s.add(wheel(x, low + r + 7, cd, 5.5, 1.5), RED_HANDLE, 0.2)
    # Косой фильтр: колба смотрит вниз
    s.add(rod_x(cd, low, r + 1.8, 34, 43), BRASS, 0)
    s.add(rod((38, low, cd), (45, low - 10, cd - 4), 3.4), BRASS, -0.2, seam=False)
    # Счётчик: латунный корпус, синяя головка с окошком
    s.add(rod_x(cd, low, r + 1.6, 48, 64), BRASS, 0)
    s.add(drum(56, cd, 8, low, low + 7), BRASS, 0)
    glass = lambda x, y, d, n: [((n[1] > 0.7) & (np.hypot(x - 56, (d - cd) / FLAT) < 6), "d9d6cc"), ((n[1] > 0.7) & (np.abs(x - 56) < 4) & (np.abs(d - cd - 0.6) < 0.8), "2c3033"),
                                ((n[1] > 0.7) & (x > 57.5) & (x < 60) & (np.abs(d - cd - 0.6) < 0.8), "a8473d")]
    s.add(drum(56, cd, 8, low + 7, low + 12), tones("4d6a86"), 0, picker(glass))
    finish(c, s, None, back=50, skirt=10)
    outline_handles(c)
    c.save("water_meter_node")


def sump_pit():
    """Приямок 1 на 1 м вровень с полом: рама из уголка, решётка из полосы, под ней тёмная вода."""
    c = Canvas(64, 64)
    # Бетонный край темнее стяжки: здесь всегда сыро
    c.rect(1, 1, 62, 62, "5a5752", 2)
    c.rect(3, 3, 60, 60, "62605b", 2)
    c.framed(6, 6, 57, 57, "5a5450", "2a2725")
    c.rect(7, 7, 56, 7, "85786c")
    c.rect(7, 7, 7, 56, "756a60")
    x0, x1, y0, y1 = 9, 54, 9, 54
    c.rect(x0 - 1, y0 - 1, x1 + 1, y1 + 1, "1b1c1c")
    # Дальняя стенка приямка видна над водой
    c.rect(x0, y0, x1, y0 + 9, "3a3834")
    c.rect(x0, y0 + 10, x1, y0 + 12, "2b2b29")
    c.rect(x0, y0 + 13, x1, y1, "222b2c")
    for y, a, b in ((y0 + 18, 14, 27), (y0 + 20, 18, 34), (y0 + 31, 33, 48), (y0 + 33, 37, 44), (y0 + 40, 12, 20)):
        c.rect(a, y, b, y, "3f5052")
    for x in range(x0 + 1, x1, 6):
        c.rect(x, y0, x + 1, y1, "6a5f57")
        c.rect(x, y0, x, y1, "85786c")
        c.rect(x + 2, y0, x + 2, y1, "171817")
    for y in (y0 + 11, y0 + 33):
        c.rect(x0, y, x1, y + 1, "7b6f64")
        c.rect(x0, y + 2, x1, y + 2, "171817")
    c.save("sump_pit", flat="плоская решётка в полу")


# ---------- Стеллаж ----------

CARD = tones("a08767")
JARS = {"red": "8a4238", "green": "6f7a45", "yellow": "a9843f", "plum": "5b3a4a"}


def jar(s, cx, cd, h, r, high, fill):
    """Банка с заготовкой: стекло с содержимым, плечики, жестяная крышка."""
    k = tones(JARS[fill])
    s.add(drum(cx, cd, r, h, h + high), k, 0.2, lambda x, y, d, n: np.where((np.abs(n[1]) < 0.5) & (np.floor(x) == math.floor(cx - r * 0.5)), 1.5, 0))
    s.add(drum(cx, cd, r * 0.8, h + high, h + high + 2.5), tones("a89a72"), 0.3)


def carton(s, x0, x1, h, high, d0, d1, seam, label=True):
    def rule(x, y, d, n):
        front, top = n[2] < -0.6, n[1] > 0.7
        middle = np.abs(x - seam) < 2
        return [(middle & (top | front & (y > h + high - 5)), "b9a27c"),
                (front & label & (x > x0 + 3) & (x < x0 + 10) & (y > h + 3) & (y < h + 8), "c4bba6"), (front & label & (np.floor(y) == h + 5) & (x > x0 + 4) & (x < x0 + 8), "6d675f")]
    s.add(box(x0, x1, h, h + high, d0, d1), CARD, 0, picker(rule))


def shelf_frame(s, wide=(3, 91), high=112, depth=25, boards=(9, 42, 76, 109)):
    """Стеллаж из бруса, полки из двух досок."""
    x0, x1 = wide
    for x in (x0, x1 - 4):
        for d in (0, depth - 4):
            s.add(box(x, x + 4, 0, high, d, d + 4), OLD_WOOD, 0 if d == 0 else -0.6)
    for h in boards:
        s.add(box(x0 + 0.5, x1 - 0.5, h, h + 3, 1, depth - 1), OLD_WOOD, 0.3, lambda x, y, d, n: np.where((n[1] > 0.7) & (np.abs(d - depth / 2) < 0.6), -2.0, 0))


def basement_shelf(view):
    """Стеллаж 1,4 м на 1,75 м, глубиной 40 см: заготовки, коробки, старые вещи."""
    w, h = 3 * CELL, 142
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    shelf_frame(s)
    a, b, m, t = 12, 45, 79, 112
    if view == 0:
        for i, (x, r, high, fill) in enumerate(((13, 5, 14, "red"), (25, 5, 14, "red"), (37, 5, 14, "green"), (49, 5, 14, "yellow"), (62, 6, 17, "green"), (77, 6, 17, "red"))):
            jar(s, x, 9 + i % 2, m, r, high, fill)
        for x, r, high, fill in ((14, 6, 17, "yellow"), (28, 6, 17, "green"), (42, 6, 17, "plum")):
            jar(s, x, 9, b, r, high, fill)
        carton(s, 53, 82, b, 17, 3, 20, 68)
        carton(s, 10, 42, a, 21, 3, 22, 27)
        for x in (54, 68, 80):
            jar(s, x, 10, a, 5.5, 15, "plum" if x == 68 else "red")
        carton(s, 14, 40, t, 12, 4, 22, 28, False)
    elif view == 1:
        carton(s, 9, 39, m, 20, 3, 22, 24)
        carton(s, 44, 66, m, 15, 4, 20, 55, False)
        s.add(drum(77, 11, 7, m, m + 13), tones("6b7f86"), 0.2)
        s.add(drum(77, 11, 7.6, m + 13, m + 15), CAST, 0.3)
        # Ящик с инструментом и бидон
        s.add(box(11, 45, b, b + 12, 4, 20), tones("4f6250"), 0.1)
        s.add(box(24, 32, b + 12, b + 15, 11, 13), CAST, 0)
        s.add(drum(59, 11, 8, b, b + 17), STEEL, 0)
        s.add(drum(59, 11, 5, b + 17, b + 22), STEEL, 0.2)
        jar(s, 78, 10, b, 5, 14, "yellow")
        carton(s, 12, 48, a, 24, 2, 22, 30)
        carton(s, 53, 84, a, 17, 3, 20, 68, False)
        # Свёрнутый ковёр наверху
        s.add(rod_x(12, t + 6, 6, 8, 84), tones("7a4a42"), 0, lambda x, y, d, n: np.where(np.isin(np.floor(x), (12, 13, 78, 79)), 1.5, 0))
    else:
        for x, r, high, fill in ((12, 5, 13, "yellow"), (24, 5, 13, "plum"), (36, 5, 13, "green")):
            jar(s, x, 9, m, r, high, fill)
        # Стопка газет с бечёвкой
        s.add(box(48, 74, m, m + 11, 3, 20), tones("a49c89"), 0, lambda x, y, d, n: np.where((np.abs(x - 61) < 1), -2.0, np.where((n[2] < -0.6) & (np.floor(y) % 3 == 0), -0.8, 0)))
        carton(s, 9, 34, b, 18, 3, 21, 22)
        s.add(drum(49, 11, 8, b, b + 15), tones("6b5b4a"), 0)
        s.add(drum(49, 11, 8.6, b + 10, b + 12), CAST, 0)
        s.add(drum(69, 11, 9, b, b + 12, 10.5), tones("5f7486"), 0.1)
        for x, fill in ((14, "red"), (28, "green"), (42, "red")):
            jar(s, x, 9, a, 6, 18, fill)
        carton(s, 52, 85, a, 22, 2, 22, 66)
    finish(c, s, None, back=50, skirt=9)
    c.save(f"basement_shelf_{view}")


# ---------- Ларь и хлам ----------

def potato_bin():
    """Ларь с картошкой 140 × 80 см: доски на стойках, перед ниже, внутри картошка горкой."""
    w, h, front, wide = 3 * CELL, 100, 28, 50
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    rnd = random.Random(5)
    x0, x1 = 3, 91
    for i in range(3):
        y = 1 + i * 13
        s.add(box(x0, x1, y, y + 12, wide - 3, wide), OLD_WOOD, (-0.2, 0, 0.2)[i])
    s.add(box(x0 + 3, x1 - 3, 0, 22, 3, wide - 3), tones("786038"), -1, casts=False)
    for i in range(2):
        s.board(x0, x1, 1 + i * 14, 14 + i * 14, 0, 3, OLD_WOOD, rnd, tone=(0.1, -0.1)[i], wear=0)
    for x in (x0, x1 - 3):
        s.add(box(x, x + 3, 0, front + 1, 3, wide - 3), OLD_WOOD, 0.2)
    for x in (x0 + 1, x1 - 6):
        s.add(box(x, x + 5, 0, front + 3, -2, 0), OLD_WOOD, 0.4)
        s.add(box(x, x + 5, 0, 43, wide - 5, wide - 3), OLD_WOOD, 0.1)
    finish(c, s, None, back=60, skirt=10)
    heap = Canvas(w, h)
    top, low = ground - 22 - round(DEPTH * (wide - 3)), ground - front - 4
    pile(heap, (x0 + 4, top - 2, x1 - 5, low), 4, POTATO, 11, 1.25)
    for x in range(w):
        for y in range(h):
            if heap.im.getpixel((x, y))[3] and s.ident[y, x] == 3:
                c.im.putpixel((x, y), heap.im.getpixel((x, y)))
    c.px = c.im.load()
    c.save("potato_bin")


def basement_junk(view):
    w, h = 3 * CELL, (132, 76, 134, 92)[view]
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    if view == 0:
        # Санки стоят на полозьях, за ними у стены две пары лыж
        for x, k, high in ((73, "7a3f36", 98), (80, "7a3f36", 96), (88, "44607f", 102)):
            s.add(ski(x, high), tones(k), 0, lambda px, y, d, n, high=high: np.where((y > 40) & (y < 47), -2.0, np.where(np.abs(px - x) < 0.6, -0.8, 0)))
        steel = STEEL
        for d in (4, 22):
            s.add(rod((10, 1.5, d), (58, 1.5, d), 1.5), steel, 0)
            s.add(rod((10, 1.5, d), (4, 8, d), 1.5), steel, 0)
            s.add(rod((4, 8, d), (6, 17, d), 1.5), steel, 0)
            s.add(rod((6, 15, d), (58, 15, d), 1.5), steel, 0)
            for x in (18, 36, 54):
                s.add(rod((x, 1.5, d), (x, 15, d), 1.4), steel, 0)
        for i, d in enumerate((2, 8, 14, 20)):
            s.add(box(8, 60, 16, 18.5, d, d + 5), tones(("9a7a4a", "a5503f", "9a7a4a", "4d6a86")[i]), 0.2)
        s.add(rod((60, 17, 4), (66, 34, 4), 1.5), steel, 0)
        s.add(rod((60, 17, 22), (66, 34, 22), 1.5), steel, 0)
        s.add(rod((66, 34, 4), (66, 34, 22), 1.5), steel, 0.3)
    elif view == 1:
        rubber = "17171a", "242427", "2f2f33", "3d3d41", "4b4b50", "57575c"
        for cx, cd, levels in ((26, 14, 3), (70, 14, 2)):
            for i in range(levels):
                tyre(s, cx + (0, 2, -1)[i], cd, i * 12, 23, rubber)
    elif view == 2:
        plank = tones("85715c")
        # Дверь прислонена к стене, перед ней доски
        s.add(leaning_x(20, 74, 106, 14, 4), tones("a39c8c"), 0, door_panels(20, 74))
        for x, wide, high, d, tone in ((5, 9, 96, 10, 0), (13, 8, 84, 8, -0.4), (70, 9, 101, 9, 0.2), (80, 8, 90, 7, -0.2)):
            s.add(leaning_x(x, x + wide, high, d, 3), plank, tone)
    else:
        carton(s, 4, 40, 0, 26, 2, 28, 22)
        carton(s, 8, 34, 26, 18, 4, 24, 21, False)
    finish(c, s, None, back=50, skirt=10)
    if view == 3:
        chair = Image.open("Assets/Sprites/Furniture/chair_1.png").convert("RGBA")
        chair = chair.crop(chair.getbbox())
        c.im.alpha_composite(chair, (52, h - 2 - chair.height))
        c.px = c.im.load()
    c.save(f"basement_junk_{view}")


def leaning_x(x0, x1, high, d0, thick, slope=0.12):
    """Доска, прислонённая к стене за ней."""
    return lambda x, h, d: np.maximum(np.maximum(np.maximum(x0 - x, x - x1), np.maximum(-h, h - high)), np.maximum(d0 - (d - slope * h), d - slope * h - d0 - thick))


def ski(x, high):
    """Лыжа 7 см шириной носком вверх."""
    return lambda px, h, d: np.maximum(np.maximum(np.abs(px - x) - 2.6 + np.clip(h - high + 7, 0, 7) * 0.33, np.maximum(-h, h - high)), np.maximum(18 + 0.08 * h - d, d - 20 - 0.08 * h))


def tyre(s, cx, cd, h0, radius, k, tall=12):
    spread = lambda x, d: np.hypot(x - cx, (d - cd) / FLAT)

    def ring(x, h, d):
        r = spread(x, d)
        return np.maximum(np.maximum(r - radius + 0.05 * (h - h0 - tall / 2) ** 2, 12.5 - r), np.maximum(h0 - h, h - h0 - tall)) * FLAT

    def grooves(x, h, d, n):
        out, r, angle = np.zeros(x.shape), spread(x, d), np.arctan2((d - cd) / FLAT, x - cx)
        side = n[1] < 0.6
        out[side & (np.floor(angle * radius / 3) % 2 == 0) & (h > h0 + 2) & (h < h0 + tall - 3)] = -1
        out[~side & (np.abs(r - 18.5) < 0.6)] = -1
        return out
    s.add(ring, k, 0, grooves)
    s.add(lambda x, h, d: np.maximum(spread(x, d) - 12.6, np.maximum(h0 - h, h - h0 - 3)) * FLAT, k, -2, seam=False)


def door_panels(x0, x1):
    """Две филёнки и ручка на старой двери."""
    def rule(x, y, d, n):
        front = n[2] < -0.6
        out = []
        for low, high in ((8, 46), (54, 98)):
            on = front & (x > x0 + 7) & (x < x1 - 7) & (y > low) & (y < high)
            inner = on & (x > x0 + 9) & (x < x1 - 9) & (y > low + 2) & (y < high - 2)
            out += [(on, "7d7668"), (inner, "968f80")]
        return out + [(front & (np.abs(x - x1 + 4) < 1.5) & (y > 46) & (y < 54), "4b4e53")]
    return picker(rule)


def basement_lamp():
    """Светильник-таблетка 28 см в решётке: круглый корпус на стене, матовый плафон, сверху ввод кабеля."""
    c = Canvas(24, 32)
    cx, cy, k = 12, 20, CAST
    # Корпус отступает от стены на 10 см: виден верх обода, на стене тень
    for y in range(32):
        for x in range(24):
            far = lambda dx, dy: math.hypot(x + 0.5 - cx - dx, y + 0.5 - cy - dy)
            if far(1.5, 3) < 9.5:
                c.dot(x, y, SHADOW)
            if min(far(0, -i) for i in range(5)) < 9.6:
                c.dot(x, y, k[0] if min(far(0, -i) for i in range(5)) > 8.7 else k[4] if y < cy - 6 else k[3])
            if far(0, 0) < 9.6:
                c.dot(x, y, k[0] if far(0, 0) > 8.7 else k[3] if y < cy else k[2])
            if far(0, 0) < 7:
                c.dot(x, y, "8a7f5e" if far(0, 0) > 6.1 else "f0e4b4" if far(-1.5, -2) < 3 else "ddcf9c" if far(-0.5, -1) < 5.2 else "c4b580")
    # Прутья решётки концами на ободе
    for y in (cy - 4, cy + 3):
        half = 7
        c.rect(cx - half, y, cx + half - 1, y, k[1])
    c.rect(cx - 1, cy - 8, cx, cy + 7, k[1])
    c.rect(cx - 1, cy - 8, cx - 1, cy + 7, k[3])
    # Сальник, в который сверху входит кабель
    c.rect(cx - 3, 1, cx + 2, 7, k[0])
    c.rect(cx - 2, 2, cx + 1, 6, k[3])
    c.rect(cx - 2, 2, cx + 1, 3, k[5])
    c.has_top = True
    c.save("basement_lamp")


ITEMS = {"heat_substation": heat_substation, "water_pump": water_pump, "water_meter_node": water_meter_node, "sump_pit": sump_pit,
         **{f"basement_shelf_{i}": (lambda i=i: basement_shelf(i)) for i in range(3)}, "potato_bin": potato_bin,
         **{f"basement_junk_{i}": (lambda i=i: basement_junk(i)) for i in range(4)}, "basement_lamp": basement_lamp}

if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()

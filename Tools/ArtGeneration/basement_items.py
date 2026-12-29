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
from market import POTATO
from networks_indoor import (BLUE_PIPE, CAST, FRAME, PAINT_GREEN, RED_HANDLE, RED_PIPE, base_frame, dial, lay_under,
                             rod_x)
from solids import DEPTH, Scene, box, post, rod_d, union
from yard import CELL, shade

BRASS = tones("8f7b4e")
STEEL = tones("9a9d9f")
FLOOR = 4      # строк под полом: там тень


RUST = "69473d"


def rust(c, *spots):
    """Потёки под сальниками и на стыках: x, y, ширина, высота. Прозрачное и обводку не трогает."""
    for x0, y0, wide, high in spots:
        for y in range(y0, y0 + high):
            # Книзу потёк сходит на нет
            for x in range(x0, x0 + max(1, round(wide * (1 - (y - y0) / high)))):
                r, g, b, a = c.im.getpixel((x, y))
                if a == 255 and r + g + b > 190:
                    c.dot(x, y, RUST)


def outline_wheels(c):
    """Красная ручка обведена снаружи. Просветы между спицами остаются просветами, а не точками."""
    paint = {solids.color(k) for k in RED_HANDLE}
    w, h = c.im.size
    source = c.im.copy()
    is_red = lambda x, y: source.getpixel((x, y)) in paint
    outside, seen = set(), set()
    for start in ((x, y) for y in range(h) for x in range(w)):
        if start in seen or is_red(*start):
            continue
        stack, area = [start], [start]
        seen.add(start)
        while stack:
            x, y = stack.pop()
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= n[0] < w and 0 <= n[1] < h and n not in seen and not is_red(*n):
                    seen.add(n)
                    stack.append(n)
                    area.append(n)
        if len(area) > 40:
            outside.update(area)
        else:
            for x, y in area:
                c.dot(x, y, "2f3134")
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if is_red(x, y) and any((x + a, y + b) in outside for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                c.dot(x, y, RED_HANDLE[0])


def flange_top(x_at, cd, r):
    """Четыре болта и отверстие трубы на верхнем фланце патрубка."""
    def rule(x, y, d, n):
        top, a, b = n[1] > 0.7, x - x_at, (d - cd) / FLAT
        return [(top & (np.hypot(a, b) < r * 0.5), "35383b")] + [(top & (np.hypot(a - i * r * 0.78, b - j * r * 0.5) < 1.1), "474a4f") for i in (-1, 1) for j in (-1, 1)]
    return picker(rule)


def wheel(cx, h, cd, r=8.5, thick=1.7):
    """Штурвал плашмя: обод эллипсом и одна спица поперёк."""
    return union(lambda x, y, d: np.hypot(np.hypot(x - cx, (d - cd) / FLAT) - r, y - h) - thick,
                 box(cx - r, cx + r, h - 0.7, h + 0.7, cd - 0.7, cd + 0.7), post(cx, cd, 1.6, h - 2, h + 1.5))


def gate_valve(s, x, cd, ch, r, stem=11, size=8.5):
    """Задвижка на трубе вдоль экрана: корпус между фланцами, крышка, шток, штурвал. x — середина."""
    for at in (x - 8, x + 5):
        s.add(rod_x(cd, ch, r + 3, at, at + 3), CAST, 0.2)
    s.add(rod_x(cd, ch, r + 1.6, x - 5, x + 5), CAST, -0.5, merge=f"valve {x}", seam=False)
    top = ch + r + 7
    s.add(box(x - 4, x + 4, ch, top, cd - 4, cd + 4), CAST, -0.2, merge=f"valve {x}", seam=False)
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
        def bent(px, h, d, cx=x + sign * bend, sign=sign):
            out, up = sign * (cx - px), low + bend - h
            thick = flat + (r - flat) * np.clip(np.arctan2(out, np.maximum(up, 1e-6)) / (math.pi / 2), 0, 1)
            return np.maximum(np.hypot(np.hypot(out, up) - bend, d - cd) - thick, np.maximum(-out, -up))
        s.add(bent, k, 0, merge=name, seam=False)
        high = top - 1 - DEPTH * cd - r * 0.6
        s.add(drum(x, cd, r, low + bend, high - 2), k, 0, merge=name, seam=False)
        s.add(drum(x, cd, r + 2.5, high - 3, high), CAST, 0.3, flange_top(x, cd, r + 2.5))


def thermometer(s, x, foot, cd):
    """Спиртовой термометр в оправе на трубе."""
    s.add(box(x - 2, x + 2, foot, foot + 5, cd - 1.5, cd + 1.5), BRASS, 0)
    s.add(box(x - 2.5, x + 2.5, foot + 5, foot + 17, cd - 1.5, cd + 1.5), BRASS, 0.2,
          picker(lambda px, h, d, n: [((n[2] < -0.6) & (np.abs(px - x) < 1), "dcdad2"), ((n[2] < -0.6) & (np.abs(px - x) < 1) & (h < foot + 12), "93403a")]))


def heat_substation():
    """Элеваторный узел 2,5 на 1 м: подача спереди через грязевик в элеватор, обратка сзади выше, перемычка подмешивает её в подачу.

    Патрубки подачи x = 24 и 112, обратки 48 и 136, верх в 112 px: сюда приходят трубы подвала."""
    w, h = 5 * CELL, 150
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 10, 152, 4, 54, 10, 146)
    r, front, back, low, high = 6, 14, 42, 26, 50
    for x in (54, 122):
        s.add(box(x, x + 6, 6, high - 4, back + 6, back + 10), FRAME, 0.2)
    pipe_up(s, "supply", RED_PIPE, front, r, low, (24, 112), (112, 112))
    pipe_up(s, "return", BLUE_PIPE, back, r, high, (48, 136), (112, 112))
    # Грязевик: бочка на лапах, лапы стоят на переднем брусе
    for x in (54, 70):
        s.add(box(x, x + 4, 6, 18, 5, 9), FRAME, 0.3)
    under_lid = lambda x, y, d, n: np.where((y > 36) & (n[1] < 0.5), -1.2, 0)
    s.add(drum(64, front, 11.5, 11, 42), RED_PIPE, -0.1, under_lid)
    s.add(drum(64, front, 14, 40, 43), CAST, 0)
    s.add(drum(64, front, 14, 43, 46), CAST, 0.3)
    gate_valve(s, 41, front, low, 5, 12)
    gate_valve(s, 72, back, high, 5, 12)
    # Элеватор: камера смешения сужается в горловину, сверху в неё приходит обратка
    for x in (79, 100):
        s.add(rod_x(front, low, 8.5, x, x + 3), CAST, 0.2)
    chamber = lambda x, y, d: np.maximum(np.hypot(y - low, d - front) - np.interp(x, (82, 91, 95, 100), (8, 8, 5.4, 6)), np.maximum(82 - x, x - 100))
    s.add(chamber, CAST, -0.2)
    s.add(rod((87, low, front), (87, high, back), 4), BLUE_PIPE, 0, merge="return", seam=False)
    s.add(rod((87, low + 5, front + 6), (87, low + 8, front + 9), 6), CAST, 0.2)
    s.add(rod_x(back, high, 6.4, 82, 92), CAST, 0)
    # Стойка под элеватором
    s.add(box(88, 94, 6, low - 5, 5, 9), FRAME, 0.2)
    dial(s, 64, 46, 12, front)
    thermometer(s, 97, high + 3, back)
    finish(c, s, None, back=80, skirt=10)
    outline_wheels(c)
    # Тень стояка на трубе за ним и ржавчина у сальников
    for y in range(ground - 94, ground - 78):
        for x in (119, 120):
            r0, g0, b0, a0 = c.im.getpixel((x, y))
            if b0 > r0 and a0 == 255:
                c.dot(x, y, shade("5c7688", 0.78))
    rust(c, (42, ground - 44, 2, 5), (24, ground - 60, 2, 9), (73, ground - 91, 2, 4))
    lay_under(c, [(13, ground - 4, 154, ground - 2), (16, ground - 42, 146, ground - 38), (16, ground - 42, 19, ground - 9), (52, ground - 15, 80, ground - 9)])
    c.save("heat_substation")


def water_pump():
    """Насосная установка 1,5 на 1 м: два вертикальных насоса и бак на плите, спереди коллектор. Патрубки x = 14 и 82, верх в 72 px."""
    w, h = 3 * CELL, 112
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    base_frame(s, 4, 92, 2, 54, 4, 86)
    s.add(box(22, 86, 6, 8, 7, 48), FRAME, -0.5)
    low, front, back, r, tank = 18, 6, 38, 3.5, tones("8c4d45")
    pipe_up(s, "out", BLUE_PIPE, back, r, 20, (30, 82), (None, 72), 6)
    pipe_up(s, "in", BLUE_PIPE, front, r, low, (14, 62), (72, None), 6)
    # Затвор на вводе
    for a, b in ((36, 39), (43, 46)):
        s.add(drum(14, front, r + 2.5, a, b), CAST, 0.2)
    s.add(drum(14, front, r + 1.4, 39, 43), CAST, -0.6)
    s.add(box(14, 25, 40, 42, front - 7, front - 5), RED_HANDLE, 0.2)
    s.add(rod_x(front, low, r + 2, 61, 64), CAST, 0.2)
    s.add(box(42, 46, 8, low - 2, front - 1, front + 3), FRAME, 0.3)
    s.add(rod_x(front, low, r + 0.8, 42, 46), CAST, 0)
    dial(s, 44, low + 3, 12, front)
    for i, cx in enumerate((33, 55)):
        s.add(box(cx - 9, cx + 9, 8, 11, 16, 34), FRAME, 0.6)
        s.add(rod_d(cx, low, r, front, 24), BLUE_PIPE, 0, seam=False)
        s.add(drum(cx, 25, 8.5, 11, 21), CAST, 0)
        plate = picker(lambda x, y, d, n, cx=cx, i=i: [((n[2] < -0.5) & (np.abs(x - cx) < 2.6) & (y > 33) & (y < 37) & (i == 0), "c9c1ae")])
        s.add(drum(cx, 25, 6.5, 21, 44), tones("85898c"), 0.2, plate)
        s.add(drum(cx, 25, 7.2, 28, 30), CAST, 0)
        s.add(drum(cx, 25, 8.5, 44, 47), CAST, 0.2)
        fins = lambda x, y, d, n, cx=cx: np.where((np.abs(n[1]) < 0.5) & (np.mod(np.floor(x - cx), 3) == 0), -1.0, np.where(y < 49, -1, 0))
        s.add(drum(cx, 25, 7.5, 47, 61), PAINT_GREEN, 0, fins)
        s.add(drum(cx, 25, 8.5, 61, 65), PAINT_GREEN, 0.3)
        # Клеммная коробка, от неё кабель к раме
        side = -1 if i == 0 else 1
        s.add(box(cx + side * 9 - 2.5, cx + side * 9 + 2.5, 51, 57, 20, 26), PAINT_GREEN, 0.4)
        s.add(rod((cx + side * 10, 51, 24), (cx + side * 10, 8, 26), 0.8), tones("3a3b3f"), 0)
    # Мембранный бак на ножках, подводка от коллектора
    s.add(rod((64, low, front), (76, low, front), 2), BLUE_PIPE, 0, merge="tank", seam=False)
    s.add(rod((76, low, front), (76, 24, 14), 2), BLUE_PIPE, 0, merge="tank", seam=False)
    for x in (67, 82):
        s.add(box(x, x + 3, 8, 26, 12, 15), CAST, -0.2)
    s.add(drum(76, 17, 10, 23, 41), tank, 0)
    s.add(drum(76, 17, 10.7, 31, 33), tank, -0.4)
    s.add(drum(76, 17, 10, 41, 45, 5.5), tank, 0.2)
    finish(c, s, None, back=80, skirt=10)
    outline_wheels(c)
    rust(c, (54, ground - 35, 2, 5), (62, ground - 20, 2, 5))
    lay_under(c, [(7, ground - 2, 94, ground), (10, ground - 42, 22, ground - 38), (10, ground - 42, 13, ground - 7)])
    c.save("water_pump")


def water_meter_node():
    """Водомерный узел 1,5 м на двух стойках: кран, фильтр, счётчик, кран. Патрубки x = 10 и 86, верх в 56 px."""
    w, h = 3 * CELL, 64
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    low, cd, r = 24, 13, 3.5
    pipe_up(s, "pipe", BLUE_PIPE, cd, r, low, (10, 86), (56, 56), 6)
    for x in (31, 66):
        s.add(box(x - 2, x + 2, 0, low - 3, cd - 2, cd + 2), FRAME, 0.2)
        s.add(box(x - 6, x + 6, 0, 1.6, cd - 4, cd + 4), FRAME, 0.4, picker(lambda px, y, d, n, x=x: [((n[1] > 0.7) & (np.abs(np.abs(px - x) - 4.3) < 0.7) & (np.abs(d - cd) < 0.8), "33363a")]))
        s.add(rod_x(cd, low, r + 1.3, x - 2, x + 2), CAST, 0)
    for x in (22, 75):
        s.add(rod_x(cd, low, r + 1.8, x - 4, x + 4), BRASS, 0)
        s.add(box(x - 1.5, x + 1.5, low + r, low + r + 6, cd - 1.5, cd + 1.5), BRASS, 0.3)
        s.add(wheel(x, low + r + 7, cd, 4.4, 1.2), RED_HANDLE, 0)
    # Косой фильтр: колба смотрит вниз
    s.add(rod_x(cd, low, r + 1.8, 34, 43), BRASS, 0)
    # Счётчик: латунный корпус, синяя головка с окошком
    s.add(rod_x(cd, low, r + 1.6, 48, 64), BRASS, 0)
    s.add(drum(56, cd, 8, low, low + 7), BRASS, 0)
    glass = lambda x, y, d, n: [((n[1] > 0.7) & (np.hypot(x - 56, (d - cd) / FLAT) < 6), "d9d6cc"), ((n[1] > 0.7) & (np.abs(x - 56) < 3.6) & (d > cd - 0.3) & (d < cd + 2), "2c3033"),
                                ((n[1] > 0.7) & (np.isin(np.floor(x), (53, 55, 57))) & (d > cd + 0.2) & (d < cd + 1.4), "b9b6ac"), ((n[1] > 0.7) & (np.abs(x - 57) < 0.8) & (np.abs(d - cd + 1.8) < 0.6), "a8473d")]
    s.add(drum(56, cd, 8, low + 7, low + 12), tones("4d6a86"), 0, picker(glass))
    # Откинутая крышка счётчика
    s.add(box(51, 61, low + 9, low + 15, cd + 3.5, cd + 4.5), tones("4d6a86"), 0.2)
    finish(c, s, None, back=50, skirt=10)
    outline_wheels(c)
    # Косой отвод фильтра, на конце шестигранная пробка под ключ
    k = BRASS
    for y in range(29, 37):
        x = 38 + (y - 29) // 2
        c.rect(x, y, x + 7, y, k[0])
        c.rect(x + 1, y, x + 6, y, k[3])
        c.rect(x + 1, y, x + 2, y, k[4])
        c.dot(x + 6, y, k[2])
    c.rect(40, 37, 49, 42, k[0])
    for x, tone in ((41, 5), (44, 3), (47, 2)):
        c.rect(x, 38, x + (2 if x < 47 else 1), 41, k[tone])
    lay_under(c, [(27, ground - 11, 39, ground - 6), (62, ground - 11, 74, ground - 6)])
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
    c.rect(14, y0 + 17, 25, y0 + 17, "3f5052")
    c.rect(18, y0 + 19, 32, y0 + 19, "3f5052")
    # Плавает щепка
    c.rect(37, y0 + 38, 43, y0 + 39, "6b5b47")
    c.rect(38, y0 + 37, 41, y0 + 37, "806d56")
    for i, x in enumerate(range(x0 + 1, x1, 6)):
        for y in range(y0, y1 + 1):
            # Один прут погнут, у другого выржавел кусок
            bend = (i == 3) * ((22 < y < 42) + (27 < y < 37))
            if i == 6 and y0 + 37 < y < y0 + 44:
                continue
            c.dot(x + bend, y, "85786c")
            c.dot(x + 1 + bend, y, "6a5f57")
            c.dot(x + 2 + bend, y, "171817")
        if i in (1, 4, 6):
            c.rect(x, y0 if i != 4 else y1 - 1, x + 1, y0 + 2 if i != 4 else y1, RUST)
        if i == 6:
            for y in (y0 + 37, y0 + 44):
                c.rect(x, y, x + 1, y, RUST)
    for y in (y0 + 11, y0 + 33):
        c.rect(x0, y, x1, y + 1, "7b6f64")
        c.rect(x0, y + 2, x1, y + 2, "171817")
    # Две петли, за которые решётку поднимают
    for x in (18, 40):
        c.rect(x, 53, x + 6, 59, "2a2725", 1)
        c.rect(x + 1, 54, x + 5, 58, "8f9294", 1)
        c.rect(x + 2, 55, x + 4, 57, "3a3834")
    # Скол и трещина в бетоне, потёк
    c.rect(56, 59, 61, 61, "4d4a46", 1)
    c.path(((5, 5), (3, 4), (2, 1)), "4d4a46")
    c.rect(28, 59, 35, 61, "565349", 1)
    c.save("sump_pit", flat="плоская решётка в полу")


# ---------- Стеллаж ----------

CARD = tones("a08767")
JARS = {"red": "8a4238", "green": "6f7a45", "yellow": "a9843f", "plum": "5b3a4a"}


def contact(s, x0, x1, h, d0, d1):
    """Тень предмета на полке: вправо и вперёд."""
    s.add(box(x0 + 1, x1 + 2, h, h + 0.4, max(1.2, d0 - 2), d1), OLD_WOOD, -2.2, casts=False, seam=False, line=OLD_WOOD[1])


def jar(s, cx, cd, h, r, high, fill):
    """Банка с заготовкой: под горлом чистое стекло, плечики уже, жестяная крышка."""
    k = tones(JARS[fill])
    contact(s, cx - r, cx + r - 1, h, cd - r * 0.6, cd)
    glass = picker(lambda x, y, d, n: [((np.abs(n[1]) < 0.5) & (y > h + high - 4), "a3a593"), ((np.abs(n[1]) < 0.5) & (np.floor(x) == math.floor(cx - r * 0.5)) & (y > h + 3), "c3beab")])
    s.add(drum(cx, cd, r, h, h + high - 2), k, 0.2, glass)
    s.add(drum(cx, cd, r * 0.7, h + high - 2, h + high), tones("a3a593"), -0.4, seam=False)
    s.add(drum(cx, cd, r * 0.82, h + high, h + high + 1.8), tones("a08f63"), 0.3)


def carton(s, x0, x1, h, high, d0, d1, seam, label=False, stain=False):
    contact(s, x0, x1, h, d0, d0 + 3)

    def rule(x, y, d, n):
        front, top = n[2] < -0.6, n[1] > 0.7
        middle = np.abs(x - seam) < 2
        return [(middle & (top | front & (y > h + high - 5)), "b9a27c"),
                (front & stain & (np.hypot((x - x1 + 4) / 6, (y - h) / 9) < 1), "8f7657"),
                (front & label & (x > x0 + 3) & (x < x0 + 10) & (y > h + 3) & (y < h + 8), "c4bba6"), (front & label & (np.floor(y) == h + 5) & (x > x0 + 4) & (x < x0 + 8), "6d675f")]
    s.add(box(x0, x1, h, h + high, d0, d1), CARD, 0, picker(rule))


def shelf_edges(c, ground, boards, x0, x1):
    """Нижняя кромка полки сплошной линией: вещи под ней не должны срастаться с доской."""
    for h in boards:
        c.rect(x0, ground - h - 1, x1, ground - h - 1, OLD_WOOD[0])


def shelf_frame(s, wide=(3, 91), high=112, depth=25, boards=(9, 42, 76, 109)):
    """Стеллаж из бруса, полки из двух досок."""
    x0, x1 = wide
    for x in (x0, x1 - 4):
        for d in (0, depth - 4):
            s.add(box(x, x + 4, 0, high, d, d + 4), OLD_WOOD, 0 if d == 0 else -0.6)
    # Задняя стенка из фанеры в тени полок
    s.add(box(x0 + 3, x1 - 3, boards[0], high, depth - 0.5, depth), OLD_WOOD, -2.4)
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
        for x, r, high, fill, d in ((13, 5.4, 13, "red", 9), (26, 5.4, 13, "red", 12), (38, 5.4, 13, "green", 8), (52, 5.4, 13, "yellow", 9), (66, 6.4, 16, "green", 10), (80, 6.4, 16, "red", 8)):
            jar(s, x, d, m, r, high, fill)
        for x, high, fill, d in ((15, 16, "yellow", 9), (30, 16, "green", 11), (45, 16, "plum", 8)):
            jar(s, x, d, b, 6.4, high, fill)
        carton(s, 56, 84, b, 16, 3, 20, 70)
        carton(s, 10, 42, a, 20, 3, 22, 27, label=True)
        for x, fill, d in ((56, "red", 9), (74, "plum", 11)):
            jar(s, x, d, a, 5.8, 15, fill)
        carton(s, 14, 40, t, 9, 3, 16, 28, stain=True)
    elif view == 1:
        carton(s, 10, 38, m, 18, 3, 22, 24, stain=True)
        # Стопка книг
        for i, (x0, x1, tone) in enumerate(((43, 64, "6b3f39"), (44, 63, "44607f"), (42, 62, "55694a"), (45, 64, "6b3f39"))):
            pages = picker(lambda x, y, d, n, x1=x1, i=i: [((n[2] < -0.6) & (x > x1 - 3) & (np.floor(y) != m + i * 4), "b9b2a0")])
            s.add(box(x0, x1, m + i * 4, m + i * 4 + 4, 4, 18), tones(tone), 0, pages)
        contact(s, 70, 84, m, 6, 10)
        s.add(drum(77, 11, 7, m, m + 12), tones("6b7f86"), 0.2)
        s.add(drum(77, 11, 7.6, m + 12, m + 14), CAST, 0.3)
        # Ящик с инструментом и бидон
        contact(s, 11, 45, b, 4, 8)
        s.add(box(11, 45, b, b + 12, 4, 20), tones("4f6250"), 0.1)
        s.add(box(24, 32, b + 12, b + 15, 11, 13), CAST, 0)
        contact(s, 52, 67, b, 6, 10)
        s.add(drum(59, 11, 8, b, b + 14), STEEL, -0.4)
        s.add(drum(59, 11, 5, b + 14, b + 17), STEEL, 0)
        jar(s, 78, 10, b, 5.4, 14, "yellow")
        carton(s, 12, 48, a, 20, 2, 22, 30, label=True)
        carton(s, 53, 84, a, 16, 3, 20, 68)
        # Чемодан наверху
        straps = lambda x, y, d, n: np.where(np.isin(np.floor(x), (32, 33, 62, 63)), -1.4, 0)
        s.add(box(24, 72, t, t + 11, 3, 15), tones("7a4a42"), 0, straps)
        s.add(box(43, 53, t + 4, t + 7, 1.5, 3), tones("4b3b2e"), 0)
    else:
        for x, fill, d in ((14, "yellow", 9), (27, "plum", 11), (39, "green", 8)):
            jar(s, x, d, m, 5.4, 13, fill)
        # Стопка газет с бечёвкой
        contact(s, 50, 76, m, 3, 8)
        for i in range(4):
            s.add(box(50 + (0, 1, 0, 1)[i], 76 - (0, 0, 1, 0)[i], m + i * 3, m + i * 3 + 3, 3, 20), tones("99917e"), (0, -0.4, 0.2, 0)[i], lambda x, y, d, n: np.where((np.abs(x - 62) < 0.9) | (n[1] > 0.7) & (np.abs(d - 11) < 0.9), -2.0, 0), merge="papers")
        carton(s, 10, 35, b, 18, 3, 21, 22, stain=True)
        contact(s, 42, 57, b, 5, 9)
        s.add(drum(49, 11, 8, b, b + 14), tones("6b5b4a"), 0)
        s.add(drum(49, 11, 8.6, b + 9, b + 11), CAST, 0)
        contact(s, 60, 78, b, 5, 9)
        s.add(drum(69, 11, 9, b, b + 11, 10.5), tones("5f7486"), 0.1)
        for x, fill, d in ((15, "red", 9), (30, "green", 11), (45, "red", 8)):
            jar(s, x, d, a, 6.4, 17, fill)
        carton(s, 56, 85, a, 20, 2, 22, 70, label=True)
        # Эмалированный таз
        inside = lambda x, y, d, n: np.where((n[1] > 0.7) & (np.hypot(x - 36, (d - 9) / FLAT) < 13), -2.2, 0)
        s.add(drum(36, 9, 11, t, t + 8, 14), tones("8d938f"), 0.1, inside)
        s.add(drum(36, 9, 15, t + 8, t + 9.5), tones("5f7486"), 0, inside)
    finish(c, s, None, back=50, skirt=9)
    shelf_edges(c, ground, (42, 76, 109), 7, 86)
    lay_under(c, [(7, ground - 22, 92, ground)])
    c.save(f"basement_shelf_{view}")


# ---------- Ларь и хлам ----------

def tuber(c, rnd, x, y, a, inside):
    b, turn = a * rnd.uniform(0.68, 0.8), rnd.uniform(-0.6, 0.6)
    hi, base, low, line = rnd.choice(POTATO)
    for j in range(-7, 8):
        for i in range(-7, 8):
            px, py = round(x) + i, round(y) + j
            u, v = (i * math.cos(turn) + j * math.sin(turn)) / a, (j * math.cos(turn) - i * math.sin(turn)) / b
            far = math.hypot(u, v)
            if far > 1.1 or not inside(px, py):
                continue
            light = -j / b - i / a * 0.4
            c.dot(px, py, line if far > 0.86 and light < 0.6 else low if light < -0.4 else hi if light > 0.4 and far < 0.62 else base)
    if rnd.random() < 0.25:
        c.dot(round(x) + 1, round(y), low)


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
        s.board(x0, x1, 1 + i * 14, 14 + i * 14, 0, 3, OLD_WOOD, rnd, tone=(0.1, -0.1)[i], wear=0, marks=0)
    for x in (x0, x1 - 3):
        s.add(box(x, x + 3, 0, front + 1, 3, wide - 3), OLD_WOOD, 0.2)
    for x in (x0 + 1, x1 - 6):
        s.add(box(x, x + 5, 0, front + 3, -2, 0), OLD_WOOD, 0.4)
        s.add(box(x, x + 5, 0, 43, wide - 5, wide - 3), OLD_WOOD, 0.1)
    finish(c, s, None, back=60, skirt=10)
    x0, x1, top, low = 7, 86, ground - 22 - round(DEPTH * (wide - 3)) - 2, ground - front - 4
    is_open = lambda x, y: 0 <= x < w and 0 <= y < h and s.ident[y, x] == 3
    # Тень задней доски, перед ней неровная горка
    crest = lambda x: top + 6 - round(3 * math.sin((x - x0) / (x1 - x0) * math.pi) + 1.2 * math.sin(x / 7))
    for y in range(top - 2, low + 1):
        for x in range(x0 - 2, x1 + 3):
            if is_open(x, y):
                c.dot(x, y, "3a2d1f" if y < crest(x) else "5f4a2a")
    spots = []
    for _ in range(4000):
        x, y, a = rnd.uniform(x0, x1), rnd.uniform(top, low + 1), rnd.uniform(4.3, 5.8)
        if y - 3 > crest(x) and all(math.hypot(x - i, (y - j) * 1.4) > (a + b) * 0.76 for i, j, b in spots):
            spots.append((x, y, a))
    for x, y, a in sorted(spots, key=lambda i: i[1]):
        tuber(c, rnd, x, y, a, is_open)
    for x in range(x0 - 1, x1 + 2):
        if is_open(x, low):
            c.dot(x, low, OLD_WOOD[0])
    # Горка с верхом: несколько клубней лежат на кромке передней доски
    for x, a in ((17, 5), (27, 4.4), (49, 5.4), (70, 4.6), (79, 5)):
        tuber(c, rnd, x, low - 1, a, lambda px, py: py <= low + 2)
    for x in (13, 80):
        for y in (ground - 25, ground - 18, ground - 11, ground - 4):
            c.dot(x, y, OLD_WOOD[0])
    c.save("potato_bin")


def basement_junk(view):
    w, h = 3 * CELL, (132, 76, 136, 92)[view]
    ground = h - FLOOR
    c, s = Canvas(w, h), Scene(w, h, ground)
    if view == 0:
        # Санки на полозьях: гнутая трубка, четыре планки, спинка-ручка
        for d in (4, 22):
            curve = [(58, 1.5), (14, 1.5), (9, 2.5), (5.5, 5), (4, 9), (4.5, 13), (7, 16), (12, 17)]
            for a, b in zip(curve, curve[1:]):
                s.add(rod((*a, d), (*b, d), 1.5), STEEL, 0, merge=f"runner {d}", seam=False)
            for x in (18, 36, 54):
                s.add(rod((x, 1.5, d), (x, 15, d), 1.4), STEEL, 0, merge=f"runner {d}", seam=False)
            s.add(rod((59, 17, d), (66, 34, d), 1.5), STEEL, 0)
        s.add(rod((66, 34, 4), (66, 34, 22), 1.5), STEEL, 0.3)
        for i, d in enumerate((2, 8, 14, 20)):
            worn = lambda x, y, d, n, i=i: [((np.abs(x - (0, 24, 0, 45)[i]) < 3) & (i % 2 == 1) & (n[1] > 0.7), "8a7150")]
            s.add(box(8 + (0, 1, 0, 2)[i], 60 - (1, 0, 0, 1)[i], 16, 18.5, d, d + 5), tones(("9a7a4a", "9c5145", "9a7a4a", "4d6a86")[i]), 0.2, picker(worn))
    elif view == 1:
        rubber = "17171a", "242427", "2f2f33", "3d3d41", "4b4b50", "57575c"
        for cx, cd, levels in ((25, 14, 3), (71, 14, 2)):
            for i in range(levels):
                tyre(s, cx + (0, 2, -1)[i], cd, i * 12, (23, 22.5, 22)[i], rubber, step=(3, 4, 2.6)[i] + (cx > 50) * 0.5, dust=(cx > 50 and i == 1) * 0.8)
    elif view == 3:
        carton(s, 6, 42, 0, 26, 2, 30, 24, label=True)
        carton(s, 13, 38, 26, 16, 11, 27, 27)
    finish(c, s, None, back=50, skirt=10)
    if view == 0:
        # Пара лыж и палки прислонены к стене позади санок
        back = Canvas(w, h)
        foot = ground - 14
        for x, lean, top, tone, wide in ((69, 4, 20, "7a3f36", 6), (77, 4, 17, "7a3f36", 6)):
            leaning_strip(back, x, foot, x + lean, foot - 104 + (x > 75) * -2, wide, tones(tone))
        for x, lean, ring in ((87, 1, foot - 9), (92, 1, foot - 13)):
            pole(back, x, foot, x + lean, foot - 84, ring)
        back.im.alpha_composite(c.im)
        c.im = back.im
        c.px = c.im.load()
        lay_under(c, [(10, ground - 13, 59, ground - 3)])
        # Тень вплотную к полозу, иначе санки висят
        for y in range(ground - 14, h):
            for x in range(68):
                if c.im.getpixel((x, y))[3] < 255 and (y > ground - 3 or x < 10 or x > 60):
                    c.im.putpixel((x, y), (0, 0, 0, 0))
        c.px = c.im.load()
    if view == 2:
        old_door(c, ground)
    if view == 3:
        chair = Image.open("Assets/Sprites/Furniture/chair_1.png").convert("RGBA")
        chair = chair.crop(chair.getbbox())
        c.im.alpha_composite(chair, (48, h - 4 - chair.height))
        c.px = c.im.load()
    c.has_top = True
    c.save(f"basement_junk_{view}")


def leaning_strip(c, x0, y0, x1, y1, wide, k):
    """Лыжа, прислонённая к стене: наклон уступами, носок сужен и загнут, посередине крепление. Низ y0, верх y1."""
    for y in range(y1, y0 + 1):
        x = round(x0 + (x1 - x0) * (y0 - y) / (y0 - y1))
        # Носок сходится к середине
        nose = (y - y1 < 7) + (y - y1 < 2)
        x, half = x + nose, wide - 2 * nose
        c.rect(x + half + 1, y, x + half + 2, y, SHADOW)
        c.rect(x, y, x + half, y, k[0])
        if y1 < y < y0:
            c.rect(x + 1, y, x + half - 1, y, k[3])
            c.dot(x + 1, y, k[4])
            c.dot(x + half // 2, y, k[2])
        if (y0 + y1) // 2 - x0 % 4 < y < (y0 + y1) // 2 + 9 - x0 % 4:
            c.rect(x + 1, y, x + half - 1, y, "3a3c3f")
    c.rect(x0, y0 + 1, x0 + wide + 2, y0 + 2, SHADOW)


def pole(c, x0, y0, x1, y1, ring):
    """Лыжная палка: бамбук, кольцо у низа, ремешок у ручки."""
    for y in range(y1, y0 + 1):
        x = round(x0 + (x1 - x0) * (y0 - y) / (y0 - y1))
        c.dot(x + 2, y, SHADOW)
        c.dot(x, y, "a08a5c" if y > y1 + 12 else "4b3b2e")
        c.dot(x + 1, y, "6b5a3a" if y > y1 + 12 else "33271f")
    c.rect(x0 - 2, ring, x0 + 2, ring + 2, "3a3c3f", 1)
    c.rect(x0 - 1, ring + 1, x0 + 1, ring + 1, "9a9d9f")


def old_door(c, ground):
    """Снятая дверь и доски у стены. Полотно — перекрашенная копия двери художника, укороченная на 12 строк."""
    door = Image.open("Assets/Sprites/Furniture/door.png").convert("RGBA")
    rows = [y for y in range(door.height) if not 30 <= y < 36 and not 92 <= y < 98]
    lights = sorted({sum(door.getpixel((x, y))[:3]) for y in rows for x in range(64)})
    paint = tones("8f9183")
    top = ground - 8 - len(rows)
    for j, y in enumerate(rows):
        for x in range(64):
            level = sum(door.getpixel((x, y))[:3]) / 3
            c.dot(14 + x, top + j, paint[0] if level < 38 else paint[2] if level < 55 else paint[3] if level < 68 else paint[4] if level < 110 else paint[5])
    c.rect(14, top, 77, top, paint[0])
    c.rect(14, top, 14, ground - 9, paint[0])
    c.rect(77, top, 77, ground - 9, paint[0])
    # Ручку сняли, краска сбита
    c.rect(69, top + 60, 76, top + 78, paint[3])
    c.rect(71, top + 66, 73, top + 68, "2b2622", 1)
    for x, y, wide, high in ((20, ground - 14, 6, 4), (58, ground - 13, 9, 3), (15, top + 40, 3, 7), (40, top + 58, 5, 2)):
        c.rect(x, y, x + wide, y + high, "765e48", 1)
        c.rect(x + 1, y, x + wide - 1, y, paint[2])
    for y in (top + 14, top + 88):
        c.framed(12, y, 16, y + 9, "64686d", "2d2f33")
    c.rect(16, ground - 8, 80, ground - 6, SHADOW)
    c.rect(78, top + 6, 80, ground - 9, SHADOW)
    wood = OLD_WOOD
    # Доска наискось поверх двери и одна прямо
    for x0, y0, x1, y1, wide, tone in ((3, ground - 5, 7, ground - 92, 8, 3), (62, ground - 4, 81, ground - 112, 10, 4)):
        for y in range(y1, y0 + 1):
            x = round(x0 + (x1 - x0) * (y0 - y) / (y0 - y1))
            for a in (x + wide + 1, x + wide + 2):
                # На двери тень своя, непрозрачная: иначе сквозь полотно видна стена
                if c.im.getpixel((a, y))[3] < 255:
                    c.dot(a, y, SHADOW)
                elif y < ground - 8:
                    c.dot(a, y, paint[0] if a in (14, 77) else shade(paint[2], 0.7))
            c.rect(x, y, x + wide, y, wood[0])
            if y1 < y < y0:
                c.rect(x + 1, y, x + wide - 1, y, wood[5] if y < y1 + 4 else wood[tone])
                if y >= y1 + 4:
                    c.dot(x + 1, y, wood[tone + 1])
                    if (y - y1) % 41 < 24:
                        c.dot(x + 3 + wide // 4, y, wood[tone - 1])
        for y in (y1 + 9, y0 - 8):
            c.dot(round(x0 + (x1 - x0) * (y0 - y) / (y0 - y1)) + wide // 2, y, wood[0])
        c.rect(x0 + 1, y0 + 1, x0 + wide + 3, y0 + 2, SHADOW)
    # Третья лежит на полу перед дверью
    c.rect(18, ground + 1, 60, ground + 2, SHADOW)
    c.framed(15, ground - 8, 58, ground, wood[3], wood[0])
    c.rect(16, ground - 7, 57, ground - 4, wood[5])
    c.rect(24, ground - 6, 41, ground - 6, wood[4])
    c.rect(16, ground - 3, 57, ground - 3, wood[2])


def tyre(s, cx, cd, h0, radius, k, tall=12, step=3, dust=0):
    spread = lambda x, d: np.hypot(x - cx, (d - cd) / FLAT)

    def ring(x, h, d):
        r = spread(x, d)
        return np.maximum(np.maximum(r - radius + 0.05 * (h - h0 - tall / 2) ** 2, 12.5 - r), np.maximum(h0 - h, h - h0 - tall)) * FLAT

    def grooves(x, h, d, n):
        out, r, angle = np.zeros(x.shape), spread(x, d), np.arctan2((d - cd) / FLAT, x - cx)
        side = n[1] < 0.6
        out[side & (r > 16) & (np.floor(angle * radius / step) % 2 == 0) & (h > h0 + 2) & (h < h0 + tall - 3)] = -1
        out[~side & (np.abs(r - 18.5) < 0.6)] = -1
        return out + dust * ~side
    s.add(ring, k, 0, grooves)
    s.add(lambda x, h, d: np.maximum(spread(x, d) - 12.6, np.maximum(h0 - h, h - h0 - 3)) * FLAT, k, -2, seam=False)


def basement_lamp():
    """Светильник НСП 22 × 28 см: литой патрон на стене, под ним плафон в проволочной сетке, сверху входит кабель."""
    c = Canvas(24, 32)
    k, wire = CAST, "4f5255"
    # Тень на стене
    c.rect(8, 12, 20, 30, SHADOW, 4)
    c.rect(11, 0, 12, 7, "3a3b3f")
    c.rect(11, 0, 11, 7, "55575c")
    # Плафон, внутри лампочка
    c.rect(6, 13, 17, 29, "5b553f", 4)
    c.rect(7, 14, 16, 28, "b3a67a", 4)
    c.rect(8, 15, 14, 26, "cdbf8e", 3)
    c.rect(9, 17, 12, 22, "e9dcaa", 1)
    # Сетка: прут посередине, поясок выгнут, кольцо внизу
    for x, y, tone in [(x, 20 + (x in (9, 10, 11, 12, 13, 14)), wire) for x in range(6, 18)] + [(11, y, "837a5a") for y in range(14, 28)]:
        c.dot(x, y, tone)
    c.rect(9, 28, 14, 29, wire, 1)
    # Патрон с видимым верхом и проушинами
    c.framed(3, 9, 6, 12, k[3], k[0])
    c.framed(17, 9, 20, 12, k[3], k[0])
    c.rect(5, 6, 18, 14, k[0], 1)
    c.rect(6, 7, 17, 9, k[5])
    c.rect(6, 10, 17, 13, k[3])
    c.rect(6, 10, 7, 13, k[4])
    c.rect(16, 10, 17, 13, k[2])
    c.rect(10, 5, 13, 8, k[0])
    c.rect(11, 6, 12, 7, k[4])
    c.has_top = True
    c.save("basement_lamp")


def basement_lamp_on():
    """Свет поверх basement_lamp: горит лампочка, к краю стекла сходит на нет. Прутья сетки остаются тёмными."""
    c = Canvas(24, 32)
    for y in range(15, 28):
        for x in range(7, 17):
            is_wire = x == 11 or y == 20 + (9 <= x <= 14)
            if is_wire or min(x - 7, 16 - x) + min(y - 14, 27 - y) < 4:
                continue
            far = math.hypot((x - 11) / 1, (y - 19) / 1.5)
            c.dot(x, y, (0xFF, 0xF0, 0xC4, 255) if far < 1.6 else (0xFF, 0xE2, 0xA0, 255) if far < 2.8 else (0xFF, 0xD8, 0x8A, 150) if far < 4 else (0xFF, 0xCE, 0x7A, 80) if far < 5.4 else (0, 0, 0, 0))
    c.save("basement_lamp_on", flat="свечение поверх светильника")


ITEMS = {"heat_substation": heat_substation, "water_pump": water_pump, "water_meter_node": water_meter_node, "sump_pit": sump_pit,
         **{f"basement_shelf_{i}": (lambda i=i: basement_shelf(i)) for i in range(3)}, "potato_bin": potato_bin,
         **{f"basement_junk_{i}": (lambda i=i: basement_junk(i)) for i in range(4)}, "basement_lamp": basement_lamp,
         "basement_lamp_on": basement_lamp_on}

if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()

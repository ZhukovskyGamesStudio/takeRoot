"""Частный сектор: калитки и распашные ворота под штакетник.
Запуск из корня: python Tools/ArtGeneration/gates.py [--out папка] [имена]

Своих столбов у створок нет: петли сидят на крайних столбах забора, проём от забора до забора — ровно ширина рисунка.
Доски рисует та же функция, что и сам забор, поэтому стык не виден. Открытая створка рисуется отдельно, столбик за
столбиком: повёрнутое тело даёт рваные макушки и стойки в один пиксель."""
import math
import random
import sys
from functools import partial
import guard  # не даёт писать поверх нарисованного
import draw
from draw import SHADOW, Canvas
from worn import shade
from yard import BARE, CELL, CUTS, FENCES, picket

OUT = "Assets/Sprites/Generated/Street"
LINE, LOW, BODY, TOP = "222426", "42464a", "50555a", "656b71"
STEEL_LINE, STEEL_LOW, STEEL, STEEL_HI = "494d51", "6f757a", "8f9596", "b4bcbd"
# Низ забора на строке 52, под створкой просвет. Поперечины на высоте прожилин забора
FOOT, END, HEAD, RAILS = 52, 48, 3, (15, 35)
TUBE, GAP, EDGE = 5, 3, 2


def tube(c, x, y0, y1, w=TUBE):
    c.rect(x, y0, x + w - 1, y1, LINE)
    c.rect(x + 1, y0 + 1, x + w - 2, y1 - 1, BODY)
    c.rect(x + 1, y0 + 1, x + 1, y1 - 1, TOP)
    if w > 4:
        c.rect(x + w - 2, y0 + 1, x + w - 2, y1 - 1, LOW)
    c.rect(x + 1, y0 + 1, x + w - 2, y0 + 1, STEEL_LOW)


def hinge(c, x, y):
    """Бочонок 4×8 px в щели между столбом и стойкой."""
    c.rect(x, y, x + 3, y + 7, LINE)
    c.rect(x, y + 1, x + 2, y + 6, STEEL_LOW)
    c.rect(x, y + 1, x, y + 6, "8c939a")
    c.rect(x, y + 3, x + 2, y + 3, STEEL_LINE)


def widths_of(room, count, rnd):
    room -= GAP * (count - 1)
    widths = [room // count + (i < room % count) for i in range(count)]
    rnd.shuffle(widths)
    return widths


def leaf(c, x0, x1, count, name, seed):
    """Закрытая створка: внешние края стоек x0 и x1."""
    rnd, paint = random.Random(f"{name}{seed}"), FENCES[name]
    for y in RAILS:
        c.rect(x0, y, x1, y + 5, LINE)
        c.rect(x0, y + 1, x1, y + 4, BODY)
        c.rect(x0, y + 1, x1, y + 1, STEEL_LOW)
    tube(c, x0, HEAD, END - 1)
    tube(c, x1 - TUBE + 1, HEAD, END - 1)
    x = x0 + TUBE + EDGE
    for w in widths_of(x1 - x0 + 1 - 2 * TUBE - 2 * EDGE, count, rnd):
        for y in RAILS:
            c.rect(x + w, y + 1, x + w, y + 4, LOW)
        picket(c, x, rnd.randint(1, 3 if name == "green" else 2), w, END, rnd, paint, BARE[name], CUTS[name], False)
        c.rect(x, END - 1, x + w - 1, END - 1, shade(paint.line, 1))
        x += w + GAP


def lock(c, x):
    """Накладной замок на стойке у края x: рычаг к петле, скважина, язычок наружу."""
    c.rect(x - 4, 23, x, 34, LINE)
    c.rect(x - 3, 24, x - 1, 33, LOW)
    c.rect(x - 11, 25, x - 1, 29, LINE)
    c.rect(x - 10, 26, x - 2, 26, STEEL_HI)
    c.rect(x - 10, 27, x - 2, 28, STEEL)
    c.rect(x - 2, 31, x - 2, 32, LINE)


def tongue(c, x0, x1):
    c.rect(x0, 26, x1, 30, LINE)
    c.rect(x0, 27, x1, 29, STEEL)
    c.rect(x0, 27, x1, 27, STEEL_HI)


def bolt(c, x, y, bottom):
    """Засов вдоль стойки: штырь в двух скобах, сверху загнутая ручка."""
    c.rect(x - 1, y - 1, x + 6, y + 3, LINE)
    c.rect(x, y, x + 5, y + 1, STEEL)
    c.rect(x, y, x + 5, y, STEEL_HI)
    c.rect(x - 1, y + 3, x + 2, bottom, LINE)
    c.rect(x, y + 1, x, bottom - 1, STEEL)
    c.rect(x + 1, y + 2, x + 1, bottom - 1, STEEL_LOW)
    for low in (y + 6, y + 13):
        c.rect(x - 2, low, x + 3, low + 3, LINE)
        c.rect(x - 1, low + 1, x + 2, low + 2, TOP)


def jamb(c, name, down=0):
    """Кант притвора вдоль столба в цвет его контура: закрывает торцы прожилин, которые выглядывают из-под столба."""
    c.rect(2 * CELL, RAILS[0] - 2 + down, 2 * CELL, RAILS[1] + 7 + down, FENCES[name].line)


def wicket(name, state):
    """Калитка на две клетки: проход 90 см. open — створка вглубь, open_down — к нам, во двор под забором."""
    if state != "closed":
        is_near = state == "open_down"
        c = Canvas(2 * CELL + 1, 104)
        jamb(c, name, 0 if is_near else 49)
        swing(c, 1, 58, 62, 4, name, "wicket", is_near)
        return save(c, f"wicket_{name}_{state}")
    c = Canvas(2 * CELL + 1, 55)
    c.rect(0, FOOT - 1, 2 * CELL, FOOT + 2, SHADOW)
    jamb(c, name)
    tongue(c, 60, 64)
    leaf(c, 3, 60, 4, name, "wicket")
    for y in RAILS:
        hinge(c, 0, y - 1)
    lock(c, 60)
    save(c, f"wicket_{name}_closed")


def car_gate(name, state):
    """Ворота на семь клеток: две створки по 1,7 м. Левая с замком, правую держит засов."""
    span = 7 * CELL
    if state == "open":
        c = Canvas(span + 1, 148)
        for side in (1, -1):
            swing(c, side, 107, 66, 8, name, f"gate{side}")
        return save(c, f"car_gate_{name}_open")
    c = Canvas(span + 1, 55)
    c.rect(0, FOOT - 1, span, FOOT + 2, SHADOW)
    leaf(c, 3, 110, 8, name, "gate1")
    leaf(c, 113, span - 4, 8, name, "gate-1")
    # Притвор правой створки закрывает щель, язычок замка заходит за него
    c.rect(111, HEAD, 111, END - 1, LINE)
    c.rect(112, HEAD, 113, END - 1, LOW)
    c.rect(112, HEAD, 113, HEAD, LINE)
    c.rect(112, END - 1, 113, END - 1, LINE)
    tongue(c, 110, 111)
    for y in RAILS:
        hinge(c, 0, y - 1)
        c.rect(span - 4, y - 1, span, y + 6, LINE)
        c.rect(span - 3, y, span, y + 5, STEEL_LOW)
        c.rect(span - 3, y, span - 3, y + 5, "8c939a")
        c.rect(span - 3, y + 2, span, y + 2, STEEL_LINE)
    lock(c, 110)
    bolt(c, 115, 27, FOOT)
    save(c, f"car_gate_{name}_closed")


def swing(c, side, length, angle, count, name, seed, is_near=False):
    """Створка, повёрнутая вокруг петли вглубь: лицо сжато по ширине, каждый столбик поднят на свою глубину.
    is_near — повёрнута к нам: столбики опущены, ближе всех свободный край."""
    rnd, paint = random.Random(f"{name}{seed}"), FENCES[name]
    across, rise = math.cos(math.radians(angle)), math.sin(math.radians(angle)) * 0.87
    size, down, sign = c.im.width - 1, 0 if is_near else c.im.height - 55, -1 if is_near else 1
    at = lambda x: x if side == 1 else size - 1 - x
    up = lambda x: sign * round((x - 3) / across * rise)
    far = 3 + round(length * across)

    def column(x, y0, y1, k):
        if y1 >= y0:
            c.rect(at(x), y0 + down, at(x), y1 + down, k)

    # Та же полоска тени, что под забором, идёт вслед за створкой
    for x in range(3 if side == 1 else 0, far + 1):
        column(x, FOOT - 1 - up(max(x, 3)), FOOT + 2 - up(max(x, 3)), SHADOW)
    def free_post():
        """Стойка свободного края: четыре столбика."""
        top, bottom = HEAD - up(far - 1), END - 1 - up(far - 1)
        for x, k in ((far - 3, LINE), (far - 2, TOP), (far - 1, BODY), (far, LINE)):
            column(x, top, bottom, k)
        c.rect(min(at(far - 2), at(far - 1)), top + down, max(at(far - 2), at(far - 1)), top + down, LINE)
        c.rect(min(at(far - 2), at(far - 1)), top + 1 + down, max(at(far - 2), at(far - 1)), top + 1 + down, STEEL_LOW)
        c.rect(min(at(far - 2), at(far - 1)), bottom + down, max(at(far - 2), at(far - 1)), bottom + down, LINE)

    def planks():
        """От дальней к ближней: ближняя перекрывает соседку своим контуром."""
        first, last = 7, far - 4
        edges = [first + round((last - first + 1) * i / count) for i in range(count + 1)]
        # Свет слева. Лицо левой створки смотрит вправо, правой — на свет. У повёрнутой к нам наоборот
        dim = 0.88 if (side == 1) != is_near else 1.0
        for i in range(count) if is_near else reversed(range(count)):
            a, b = edges[i], edges[i + 1]
            tone = rnd.choice((1, 0.95, 1.04)) * dim
            light, base, grain, line, damp = (shade(k, tone) for k in (paint.light, paint.base, paint.grain, paint.line, shade(paint.base, 0.74)))
            middle = up((a + b) / 2)
            head = 1 + rnd.randint(0, 1) - middle
            for x in range(a, b + 1):
                # Скруглённый или острый край доски шириной в пиксель, у косой доски выше сторона с её длинным краем
                left = x - a if side == 1 else b - x
                drop = {"round": max(0, 2 - min(left, b - a - left)), "point": max(0, 3 - 2 * min(left, b - a - left)), "slant": left > (b - a) // 2}[CUTS[name]]
                y0, y1 = head + int(drop), END - 1 - up(x)
                is_edge = x in (a, b)
                column(x, y0, y1, line if is_edge else light if left == 1 else grain if left == b - a - 1 else base)
                column(x, y0, y0, line)
                if not is_edge:
                    column(x, y0 + 1, y0 + 2, light)
                    column(x, y1 - rnd.randint(4, 5), y1 - 1, damp)
                column(x, y1, y1, line)
            # Крепёж на оси поперечин
            for y in RAILS:
                c.dot(at((a + b) // 2), y + 2 - middle + down, STEEL_LINE)
                c.dot(at((a + b) // 2), y + 3 - middle + down, line)

    def hung_post():
        """Стойка у столба и петли на ней."""
        for x, k in ((3, LINE), (4, TOP), (5, BODY), (6, BODY), (7, LINE)):
            column(x, HEAD, END - 1, k)
        x0, x1 = sorted((at(4), at(6)))
        c.rect(x0, HEAD + down, x1, HEAD + down, LINE)
        c.rect(x0, HEAD + 1 + down, x1, HEAD + 1 + down, STEEL_LOW)
        c.rect(x0, END - 1 + down, x1, END - 1 + down, LINE)
        for y in RAILS:
            for x, k in ((-1, STEEL_LOW), (0, STEEL_LOW), (1, STEEL_LOW), (2, STEEL_LOW), (3, LINE)):
                column(x, y, y + 5, k)
                column(x, y - 1, y - 1, LINE)
                column(x, y + 6, y + 6, LINE)
            column(0 if side == 1 else 2, y, y + 5, "8c939a")
            for x in (-1, 0, 1, 2):
                column(x, y + 2, y + 2, STEEL_LINE)

    for part in (hung_post, planks, free_post) if is_near else (free_post, planks, hung_post):
        part()

    level = -up(far - 1)
    if side == 1:
        # Рычаг вдоль створки к петле: накладка на стойке, сам рычаг спускается поверх последней доски
        for x in (far - 2, far - 1):
            column(x, 23 + level, 33 + level, LOW)
            column(x, 22 + level, 22 + level, LINE)
            column(x, 34 + level, 34 + level, LINE)
        lever(column, far - 1, 25 + level, sign)
    else:
        # Засов поднят: штырь по стойке, две скобы, ручка сверху
        column(far - 2, 20 + level, 43 + level, STEEL_LOW)
        column(far - 1, 20 + level, 43 + level, STEEL)
        x0, x1 = sorted((at(far), at(far - 3)))
        for y in (27, 36):
            c.rect(x0, y + level + down, x1, y + 3 + level + down, LINE)
            c.rect(x0 + 1, y + 1 + level + down, x1 - 1, y + 2 + level + down, TOP)
        lever(column, far - 1, 18 + level)


def lever(column, x, y, sign=1):
    """Ручка от стойки к петле, наклонена вместе со створкой."""
    drop = lambda i: y + sign * max(0, i - 1)
    for i in range(6):
        column(x - i, drop(i) - 1, drop(i) + 3, LINE)
    for i in range(5):
        column(x - i, drop(i), drop(i) + 2, STEEL)
        column(x - i, drop(i), drop(i), STEEL_HI)


def save(c, name):
    """Правый столб забора стоит на пиксель дальше края клетки: рисунок шире проёма на пиксель с каждой стороны, слева он пустой."""
    whole = Canvas(c.im.width + 1, c.im.height)
    whole.im.paste(c.im, (1, 0))
    c = whole
    c.has_top = True
    c.save(name)


STATES = {wicket: ("closed", "open", "open_down"), car_gate: ("closed", "open")}
THINGS = {f"{kind.__name__}_{name}_{state}": partial(kind, name, state) for kind, states in STATES.items() for name in FENCES for state in states}

if __name__ == "__main__":
    args = sys.argv[1:]
    draw.OUT = OUT
    if "--out" in args:
        at = args.index("--out")
        draw.OUT = args[at + 1]
        del args[at:at + 2]
    for thing in args or THINGS:
        THINGS[thing]()

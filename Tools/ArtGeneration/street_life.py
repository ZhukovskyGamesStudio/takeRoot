"""Уличная жизнь современного города: машины 2010-х, фонари, мусорная площадка, оградки, детские площадки.
Запуск из корня: python Tools/ArtGeneration/street_life.py [что рисовать]

Размеры в пикселях, 1 px = 1,56 см. Всё собирается из тел, см. solids.py. Формы обведены по фотографиям."""
import colorsys
import math
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
import solids
from courtyard import CONCRETE_TONES, STEEL, clean, finish, picker, rod, tones
from draw import Canvas
from solids import Scene, box, minus, post
from street import ribbed
from yard import CELL, find, ground_shadow
from yard import finish as finish_yard

OUT = "Assets/Sprites/Generated/Street"

# ---------- Машины ----------

# Тона кузова и стёкол — метки, цвет подставляется в конце
BODY = tuple(f"{i:02x}00ff" for i in range(1, 7))
GLASS, GLASS_LIGHT, GLASS_TRIM = "0100fe", "0200fe", "0300fe"
RUBBER = "17171a", "1e1e21", "26262a", "2f2f33", "3a3a3e", "47474b"
PLASTIC = "232326", "2b2b2e", "333337", "3c3c40", "47474b", "525256"
ALLOY = "3a3b3e", "6b6d70", "85878a", "9b9d9f", "adafb0", "bdbfbf"
WELL = "151518"
# Базовый цвет, стекло, блик на стекле, рамка окна
CAR_COLORS = {"white": ("b7b6b1", "2c373d", "4b5a62", "26282b"), "silver": ("8b8f91", "2a343a", "49575f", "242629"), "grey": ("5f6468", "283137", "46545b", "212326"),
              "black": ("35373b", "3b484f", "596870", "1d1e21"), "blue": ("475c74", "28333a", "46555d", "212327"), "cherry": ("6b2f2f", "2b3438", "49565c", "252325")}
# У чёрной машины верх светлее обычного, иначе он сливается с бортом
DARK_BODY = "17181b", "232427", "2c2e31", "35373b", "484a50", "55575d"

# Обводы сняты с фотографий сбоку: u — от заднего бампера к переднему, h — от земли
CARS = {
    "city_hatch": dict(
        nose_seam=57, rear_wiper=77,
        length=272, width=104, wheels=(48, 217), wheel=20, belt=62,
        outline=((5, 13), (1, 21), (0, 36), (3, 48), (8, 62), (14, 68), (31, 89), (34, 91.5), (60, 93.5), (100, 94), (134, 92.5), (149, 90), (199, 65), (230, 60), (252, 54.5), (263, 49), (269, 41), (272, 30), (271, 18), (266, 12)),
        windows=(((57, 65.5), (110, 63.5), (110, 87.5), (72, 86.5)), ((116, 63.3), (185, 61), (183, 64), (148, 85), (138, 87), (116, 87.5))), split=70,
        shield=(199, 150), rear=(14, 30), hood=(204, 258), rear_lamp=((-3, 48), (21, 49), (24, 61), (-3, 62)), lamp=((250, 41), (270, 38), (264, 48), (255, 50.5)),
        doors=(((113, 18), (113, 63)), ((187, 18), (189, 34), (190, 60)), ((72, 22), (66, 40), (55, 50), (53, 63))), handles=(62, 121), crease=((20, 53), (250, 47)), sill=18, clad=0, bumpers=(((236, 32), (252, 40)), ((26, 30), (13, 47)))),
    "city_sedan": dict(
        nose_seam=60, rear_wiper=0,
        length=279, width=103, wheels=(60, 230), wheel=20, belt=62,
        outline=((5, 13), (1, 23), (0, 42), (3, 56), (8, 65.5), (36, 68.5), (44, 69.5), (84, 88.5), (92, 90.5), (116, 92.5), (142, 92.5), (166, 90), (176, 87.5), (221, 64.5), (246, 59), (262, 53.5), (271, 47), (276, 39), (279, 29), (278, 18), (273, 12)),
        windows=(((68, 67.5), (82, 66), (127, 64), (127, 86.5), (100, 85)), ((133, 63.7), (206, 61), (203, 64), (172, 82), (160, 85.5), (133, 86.5))), split=90,
        shield=(220, 177), rear=(43, 83), hood=(226, 266), trunk=(8, 38), rear_lamp=((-3, 48), (26, 53), (23, 61), (-3, 62)), lamp=((252, 41), (276, 37), (270, 46), (259, 51)),
        doors=(((130, 18), (130, 63)), ((202, 18), (204, 34), (205, 60)), ((90, 18), (90, 22), (82, 40), (70, 50), (66, 64))), handles=(76, 139), crease=((24, 54), (256, 47)), sill=18, clad=0, bumpers=(((249, 32), (256, 40)), ((38, 33), (15, 47)))),
    "crossover": dict(
        nose_seam=64, rear_wiper=82,
        length=273, width=106, wheels=(47, 219), wheel=22, belt=70,
        outline=((8, 16), (1, 24), (0, 42), (1, 62), (4, 74), (8, 80), (20, 96), (27, 99), (56, 101.5), (95, 102.5), (128, 101), (146, 97), (203, 71.5), (232, 67), (252, 61.5), (264, 54), (270, 45), (273, 34), (272, 23), (262, 15)),
        windows=(((44, 76), (56, 74.5), (102, 72.5), (102, 95), (64, 94)), ((108, 72.3), (184, 69.5), (182, 72.5), (149, 91), (138, 94), (108, 95))), split=60,
        shield=(203, 148), rear=(7, 20), hood=(208, 258), rear_lamp=((-3, 60), (24, 62), (22, 71), (-3, 72)), lamp=((244, 52), (270, 46), (262, 55.5), (248, 58.5)),
        doors=(((105, 28), (105, 72)), ((184, 27), (186, 42), (187, 69)), ((70, 28), (64, 48), (50, 60), (44, 74))), handles=(53, 114), crease=((22, 59), (244, 54)), sill=27, clad=5, rails=(40, 135), bumpers=(((246, 40), (250, 51)), ((20, 40), (14, 60)))),
}


def smooth(points, turns=2):
    """Срезает углы ломаной: штамповка без острых изломов."""
    for _ in range(turns):
        points = [q for (a, b), (c, d) in zip(points, points[1:] + points[:1]) for q in ((a * 0.75 + c * 0.25, b * 0.75 + d * 0.25), (a * 0.25 + c * 0.75, b * 0.25 + d * 0.75))]
    return points


class Shape:
    """Расстояние до многоугольника в плоскости (u, h), посчитанное заранее на мелкой сетке."""
    PAD, FINE = 14, 4

    def __init__(self, points, width=310, height=130):
        xs, ys = np.arange(-self.PAD, width, 1 / self.FINE), np.arange(-self.PAD, height, 1 / self.FINE)
        x, y = np.meshgrid(xs, ys)
        far, is_in = np.full(x.shape, 1e9), np.zeros(x.shape, bool)
        for (ax, ay), (bx, by) in zip(points, points[1:] + points[:1]):
            t = np.clip(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / max(1e-9, (bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
            far = np.minimum(far, np.hypot(x - ax - (bx - ax) * t, y - ay - (by - ay) * t))
            if ay != by:
                is_in ^= ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay) + ax)
        self.table = np.where(is_in, -far, far).astype(np.float32)

    def __call__(self, u, h):
        i = np.clip((h + self.PAD) * self.FINE, 0, self.table.shape[0] - 1.001)
        j = np.clip((u + self.PAD) * self.FINE, 0, self.table.shape[1] - 1.001)
        a, b = i.astype(int), j.astype(int)
        p, q = i - a, j - b
        t = self.table
        return (t[a, b] * (1 - q) + t[a, b + 1] * q) * (1 - p) + (t[a + 1, b] * (1 - q) + t[a + 1, b + 1] * q) * p


def blend(a, b, r):
    """Пересечение двух тел со скруглённым ребром."""
    return np.hypot(np.maximum(a + r, 0), np.maximum(b + r, 0)) - r + np.minimum(np.maximum(a, b) + r, 0)


def line_at(points, u, h, thick=0.55):
    """Близко ли точка к ломаной: стык двери, подштамповка."""
    hit = np.zeros(np.shape(u), bool)
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        if abs(by - ay) > abs(bx - ax):
            hit |= (h >= min(ay, by)) & (h <= max(ay, by)) & (np.floor(u) == np.floor(ax + (bx - ax) * (np.floor(h) + 0.5 - ay) / (by - ay)))
        else:
            hit |= (u >= min(ax, bx)) & (u <= max(ax, bx)) & (np.floor(h) == np.floor(ay + (by - ay) * (np.floor(u) + 0.5 - ax) / (bx - ax)))
    return hit


class View:
    """Откуда смотрим на машину: сбоку (нос вправо), сзади или спереди. Обмеры машины общие: u вдоль, v поперёк."""

    def __init__(self, kind, m):
        self.kind, self.m = kind, m
        along, across = m["length"], m["width"]
        self.w, self.h, self.ground = (9 * CELL, 200, 194) if kind == "side" else (4 * CELL, 340, 334)
        self.left = (self.w - (along if kind == "side" else across)) // 2
        self.back = across + 4 if kind == "side" else along + 4

    def to_car(self, x, d):
        """Место на машине по столбцу рисунка и глубине."""
        if self.kind == "side":
            return x - self.left, d
        return (d if self.kind == "rear" else self.m["length"] - d), x - self.left

    def turn(self, n):
        """Наклон поверхности: вдоль, вверх, поперёк."""
        return (n[0], n[1], n[2]) if self.kind == "side" else (n[2] if self.kind == "rear" else -n[2], n[1], n[0])

    def solid(self, f):
        def g(x, h, d):
            u, v = self.to_car(x, d)
            return f(u, h, v)
        return g

    def marks(self, rule):
        return picker(lambda x, h, d, n: rule(self.to_car(x, d)[0], h, self.to_car(x, d)[1], self.turn(n)))


def wheel_solid(at, r, v0, v1):
    return lambda u, h, v: np.maximum(np.hypot(u - at, h - r) - r, np.maximum(v0 - v, v - v1))


def car(model, kind="side"):
    m = CARS[model]
    view = View(kind, m)
    length, wide, belt, middle = m["length"], m["width"], m["belt"], m["width"] / 2
    c, s = Canvas(view.w, view.h), Scene(view.w, view.h, view.ground)
    outline, windows = Shape(smooth(list(m["outline"]))), [Shape(cut_corners(p, 3)) for p in m["windows"]]
    lamp, rear_lamp = Shape(cut_corners(m["lamp"], 2)), Shape(cut_corners(m["rear_lamp"], 2))
    bow = lambda v: ((v - middle) / middle) ** 2
    # Над дверьми уступ: сверху видно плечо борта, стекло стоит глубже
    lean = lambda h: np.clip(h - belt, 0, 2) * 1.3 + np.maximum(h - belt - 2, 0) * 0.27 + np.maximum(24 - h, 0) * 0.12
    arch, r = m["wheel"] + 3, m["wheel"]

    def body(u, h, v):
        # Нос и корма в плане выпуклые: по краям кузов короче, чем посередине
        round_u = u + 9 * np.abs(bow(v)) ** 1.5 * np.clip((u - length * 0.62) / (length * 0.38), 0, 1) - 6 * np.abs(bow(v)) ** 1.5 * np.clip((length * 0.3 - u) / (length * 0.3), 0, 1)
        side = np.maximum(lean(h) - v, v - wide + lean(h))
        out = blend(outline(round_u, h), side, 5)
        for at in m["wheels"]:
            out = np.maximum(out, -np.maximum(np.hypot(u - at, h - r) - arch, (middle - 26) - np.abs(v - middle)))
        return out

    def marks(u, h, v, n):
        along, lift, across = n[0], n[1], -np.abs(n[2])
        edge = middle - np.abs(v - middle)
        on_side, flank = (kind == "side") & (across < -0.3) & (h < belt + 6), np.where(h > belt + 3, edge < lean(h) + 2, across < -0.3)
        up = lift > 0.55
        out = [(on_side & line_at(m["crease"], u, h), BODY[4])]
        for seam in m["doors"]:
            out.append((on_side & line_at(seam, u, h), BODY[1]))
        for at in m["handles"]:
            level = np.floor(m["crease"][0][1] + 4)
            out += [(on_side & (np.floor(h) == level) & (u > at) & (u < at + 11), BODY[5]), (on_side & (np.floor(h) == level - 1) & (u > at) & (u < at + 11), BODY[1])]
        # Стык бампера с крылом
        for a, b in m["bumpers"]:
            out.append((on_side & line_at((a, b), u, h), BODY[2]))
        out.append((h < m["sill"], PLASTIC[2]))
        if m["clad"]:
            near = np.min([np.hypot(u - at, h - r) for at in m["wheels"]], 0)
            clad = (edge < 24) & flank & (h < belt - 8) & (near < arch + m["clad"]) | (h < m["sill"])
            out += [(clad, PLASTIC[3]), (clad & (np.floor(h) == m["sill"] - 1), PLASTIC[5])]
        # Фонари заходят на борт
        lit, stop = lamp(u, h), rear_lamp(u, h)
        wrap = 0 if kind == "side" else 9
        out += [((kind != "rear") & (edge < 13 + wrap) & (lit < 0), "7d868a"), ((kind != "rear") & (edge < 13 + wrap) & (lit < -1.2), "c3cacb"), ((kind != "front") & (edge < 5 + wrap) & (edge > wrap / 6) & (stop < 0), "571f1f"), ((kind != "front") & (edge < 5 + wrap) & (edge > wrap / 6) & (stop < -1.2), "8d2f2c")]
        # Капот, крышка багажника, желобки вдоль крыши
        seam = lambda at: np.abs(edge - at) < 0.6 if kind == "side" else np.floor(edge) == at
        start, end = m["shield"][0] - 3, m["hood"][1]
        out.append((up & seam(13) & (u > start) & (u < end) & (lit > 0.6), BODY[2]))
        out.append((up & (edge > 13) & (np.floor(u + 6 * bow(v)) == end) & (kind == "side"), BODY[2]))
        if "trunk" in m:
            a, b = m["trunk"]
            out += [(up & seam(11) & (u > a) & (u < b), BODY[2]), (up & (edge > 11) & (np.floor(u) == b) & (kind == "side"), BODY[2])]
        out.append((up & seam(19) & (u > m["rear"][1]) & (u < m["shield"][1]), BODY[2]))
        # Стойки одного тона по всей длине
        for a, b in (m["rear"], m["shield"][::-1]):
            out.append((~flank & (h > belt + 3) & (u > a) & (u < b), BODY[4]))
        # Стёкла: лобовое шире у капота, низ выгнут вперёд
        low, high = m["shield"]
        t = np.clip((low - u) / (low - high), 0, 1)
        shield = (np.abs(v - middle) < middle - 9 - 9 * t) & (u < low - 5 * bow(v)) & (u > high - 2 * bow(v)) & (h > belt - 2)
        far = (v - middle) * 0.55 + (u - low) * 0.8
        out += [(shield, GLASS), (shield & (np.mod(far + 40, 62) < 9), GLASS_LIGHT), (shield & (np.mod(far + 27, 62) < 2.2), GLASS_LIGHT), (shield & (u > low - 5 * bow(v) - 3), GLASS_TRIM)]
        for at in (0.22, 0.62):
            wiper = (v - wide * at) / (wide * 0.3)
            out.append((shield & (kind != "rear") & (wiper > 0) & (wiper < 1) & (np.abs(u - (low - 4 - 5 * bow(v) - 5 * (1 - wiper))) < 0.8), WELL))
        low, high = m["rear"]
        t = np.clip((u - low) / (high - low), 0, 1)
        back = (np.abs(v - middle) < middle - 10 - 7 * t) & (u > low + 3 * bow(v)) & (u < high) & (h > belt)
        far = (v - middle) * 0.55 - (u - low) * 0.8
        out += [(back, GLASS), (back & (np.mod(far + 14, 62) < 8), GLASS_LIGHT)]
        # Боковые окна в чёрной рамке, блик наискось через оба
        pane = np.min([p(u, h) for p in windows], 0)
        a, b = max(m["windows"][0], key=lambda p: (p[0], -p[1])), m["windows"][1][0]
        between = flank & (u > a[0] - 4) & (u < b[0] + 4) & (h > a[1] - 1) & (h < max(p[1] for p in m["windows"][1] if p[0] == b[0]) + 0.5)
        if kind != "side":
            # С торца стекло видно узкой полосой: рамка и блики превращаются в крошку
            return out + [(flank & (edge > 3) & ((pane < 1) | between), GLASS)]
        slope = u - h * 0.75
        out += [(flank & (pane < 1.4), GLASS_TRIM), (between, GLASS_TRIM), (flank & (pane < 0), GLASS), (flank & (pane < 0) & (np.mod(slope + 26, 74) < 10), GLASS_LIGHT),
                (flank & (pane < 0) & (np.abs(np.mod(slope + 26, 74) - 14) < 1), GLASS_LIGHT), (flank & (pane < 0) & (np.floor(u) == m["split"]), GLASS_TRIM)]
        return out

    s.add(view.solid(lambda u, h, v: np.maximum.reduce([14 - u, u - length + 14, 9 - h, h - 40, 14 - v, v - wide + 14])), RUBBER, -1.5, seam=False)
    s.add(view.solid(body), BODY, 0, view.marks(marks), merge="body")

    def spokes(u, h, v, n):
        at = np.where(np.abs(u - m["wheels"][0]) < 30, *m["wheels"])
        far, turn = np.hypot(u - at, h - r), np.mod(np.arctan2(h - r, u - at) - np.pi / 2 + np.where(at < 100, np.pi / 5, 0), 2 * np.pi / 5)
        off = np.minimum(turn, 2 * np.pi / 5 - turn) * far
        arm = (far < r - 6.5) & (off < 1.4 + far * 0.13)
        return [(far < r - 6.5, WELL), (arm, ALLOY[3]), (arm & (h > r + 1), ALLOY[4]), (far < 2.6, ALLOY[2])]
    for at in m["wheels"]:
        s.add(view.solid(wheel_solid(at, r, 3, 22)), RUBBER, 0, view.marks(lambda u, h, v, n: [(h > 2 * r - 4, WELL)]))
        s.add(view.solid(lambda u, h, v, at=at: np.maximum(np.hypot(u - at, h - r) - r + 5, np.maximum(2 - v, v - 20))), ALLOY, 0, view.marks(spokes), seam=False)
        if kind != "side":
            s.add(view.solid(wheel_solid(at, r, wide - 22, wide - 3)), RUBBER, 0)
    if kind != "side":
        # Покрышки, которые выглядывают из-под бампера
        near = (8, 40) if kind == "rear" else (length - 40, length - 8)
        for a in (4, wide - 17):
            s.add(view.solid(lambda u, h, v, a=a: np.maximum.reduce([near[0] - u, u - near[1], h - 24, a - v, v - a - 13, (np.abs(v - a - 6.5) - 6.5 + 2 - np.minimum(h, 2))])), RUBBER, 0)
    # Зеркала на ножке у переднего угла окна
    at = m["windows"][1][1][0] - 7
    for a, b in ((-9, 6), (wide - 6, wide + 9)):
        s.add(view.solid(lambda u, h, v, a=a, b=b: np.maximum.reduce([(np.hypot((u - at - 4) / 5.5, (h - belt - 3) / 4.6) - 1) * 4, a - v, v - b, (np.hypot((v - (a + b) / 2) / (b - a) * 2, (h - belt - 3) / 4.6) - 1.12) * 4])), BODY, 0, view.marks(lambda u, h, v, n, a=a: [((n[0] < -0.6) & (np.abs(h - belt - 3) < 2.6) & (np.abs(v - np.where(a < 0, -4, wide + 4)) < 3), GLASS_LIGHT)]), merge="mirror")
    if "rails" in m:
        a, b = m["rails"]
        for v0 in (13, wide - 16.5):
            s.add(view.solid(lambda u, h, v, v0=v0: np.maximum.reduce([a - u, u - b, 99 - h, h - 104 + np.maximum(a + 2 - u, 0) + np.maximum(u - b + 2, 0), v0 - v, v - v0 - 3.5])), PLASTIC, 0.5, None if kind == "side" else view.marks(lambda u, h, v, n: [(u > 0, PLASTIC[4])]))
    im = clean(finish_yard(c, s, None, under=car_shadow(view), back=view.back, skirt=0))
    im = steady(im)
    if kind != "side":
        im = trim_glass(im)
    if kind != "side":
        end_details(im, m, view)
    save_colors(im, f"car_{model}" + ("" if kind == "side" else f"_{kind}"))


def steady(im):
    """Граница тонов, которая дрожит через пиксель, становится ровной."""
    px = im.load()
    for x in range(im.width):
        for y in range(2, im.height - 2):
            if px[x, y - 1] == px[x, y + 1] != px[x, y] and (px[x, y - 2] == px[x, y] or px[x, y + 2] == px[x, y]) and px[x, y - 1][3] == px[x, y][3] == 255:
                px[x, y] = px[x, y - 1]
    return im


def trim_glass(im):
    """Одинокие точки вдоль ровного края стекла."""
    px, glass = im.load(), [solids.color(k) for k in (GLASS, GLASS_LIGHT, GLASS_TRIM)]
    for y in range(1, im.height - 1):
        for x in range(1, im.width - 1):
            sides = px[x - 1, y], px[x + 1, y]
            is_glass = [k in glass for k in sides]
            if px[x, y][3] == 255 and (px[x, y] not in glass and all(is_glass) and px[x, y] != solids.color(WELL) or px[x, y] in glass and not any(is_glass)):
                px[x, y] = sides[0]
    return im


def end_details(im, m, view):
    """Корма и нос рисуются по пикселям: номер, решётка, стыки. Видны на машине, стоящей поперёк экрана."""
    c = Canvas(*im.size)
    c.im, c.px = im, im.load()
    middle, low = view.w // 2, 9 if m["clad"] else 0
    Y = lambda h: round(view.ground - h - 3)

    def pair(x0, x1, h0, h1, k):
        for a, b in ((middle - x1, middle - x0), (middle + x0 - 1, middle + x1 - 1)):
            c.rect(a, Y(h1), b, Y(h0), k)

    def across(half, h, sag, k):
        for x in range(middle - half, middle + half):
            c.dot(x, Y(h) + round(sag * (1 - ((x + 0.5 - middle) / half) ** 2)), k)

    def plate(h):
        c.rect(middle - 19, Y(h + 5), middle + 18, Y(h - 5), BODY[1])
        c.rect(middle - 17, Y(h + 3), middle + 16, Y(h - 3), "c3c2bc")
        letters(h)

    def letters(h):
        # Буква, три цифры, две буквы, за чертой регион
        for x, size in ((-15, 2), (-11, 1), (-8, 1), (-5, 1), (-1, 2), (3, 2), (11, 1), (14, 1)):
            c.rect(middle + x, Y(h + 1), middle + x + size, Y(h - 1), "57575a")
        c.rect(middle + 8, Y(h + 3), middle + 8, Y(h - 3), "8d8c87")
    if view.kind == "rear":
        # Обрывки нижней строки стекла красятся в цвет двери
        panes = tuple(int(GLASS[i:i + 2], 16) for i in (0, 2, 4)), tuple(int(GLASS_LIGHT[i:i + 2], 16) for i in (0, 2, 4))
        rows = [[x for x in range(middle - 34, middle + 34) if im.getpixel((x, y))[:3] in panes] for y in range(im.height)]
        for y in range(im.height - 1, im.height // 2, -1):
            if rows[y] and len(rows[y]) < 40 and not rows[y + 1]:
                for x in rows[y]:
                    im.putpixel((x, y), im.getpixel((x, y + 1)))
                rows[y] = []
        across(41, 32 + low, 2, BODY[1])
        # Дверь багажника: стыки от стекла вниз вдоль фонарей
        if "trunk" in m:
            pair(39, 39, 34, m["rear_lamp"][0][1] - 1, BODY[2])
            at = round(view.ground - m["belt"] - 7.5 - solids.DEPTH * m["trunk"][1])
            c.rect(middle - 41, at, middle + 40, at, BODY[2])
        else:
            pair(39, 39, 34 + low, m["belt"] + 6, BODY[2])
            for i in range(24):
                c.dot(middle - 4 + i, Y(m["rear_wiper"]) - i // 4, WELL)
                c.dot(middle - 4 + i, Y(m["rear_wiper"]) - i // 4 - 1, WELL)
            c.rect(middle - 6, Y(m["rear_wiper"] - 2), middle - 3, Y(m["rear_wiper"]), WELL)
        plate(43 + low)
        pair(28, 39, 23 + low, 25 + low, "7a2f2c")
        pair(41, 44, m["rear_lamp"][0][1] + 6, m["rear_lamp"][0][1] + 9, "b9b4ab")
    else:
        across(30, m["nose_seam"], 1, BODY[2])
        bars = (39, 36) if m["clad"] else (39,)
        c.rect(middle - 27, Y(41 + low), middle + 26, Y(bars[-1] - 3 + low), PLASTIC[1])
        for h in bars:
            c.rect(middle - 25, Y(h + low), middle + 24, Y(h + low), PLASTIC[5])
        for i, h in enumerate(range(17 + low, 29 + low)):
            c.rect(middle - 32 + i // 2, Y(h), middle + 31 - i // 2, Y(h), PLASTIC[1])
        c.rect(middle - 17, Y(26 + low), middle + 16, Y(20 + low), "c3c2bc")
        letters(23 + low)
        # Под гнездом остаётся бампер, иначе фара сливается с шиной
        lift = low or 5
        pair(36, 45, 20 + lift, 26 + lift, PLASTIC[1])
        pair(38, 42, 22 + lift, 24 + lift, "aeb5b6")


def cut_corners(points, size):
    """Срез каждого угла на size пикселей."""
    out = []
    for (px, py), (x, y), (nx, ny) in zip(points[-1:] + points[:-1], points, points[1:] + points[:1]):
        for ax, ay in ((px, py), (nx, ny)):
            k = min(0.4, size / max(1e-6, math.hypot(ax - x, ay - y)))
            out.append((x + (ax - x) * k, y + (ay - y) * k))
    return out


def car_shadow(view):
    """Пятно под днищем: под самой машиной темно, спереди выглядывает узкая полоса со скруглёнными углами."""
    m = view.m
    im = Image.new("RGBA", (view.w, view.h))
    size = m["length"] if view.kind == "side" else m["width"]
    for y in range(view.h):
        for x in range(view.w):
            u, out = x + 0.5 - view.left, y + 0.5 - view.ground
            inset = 5 + max(0, out + 1) ** 1.7
            if -40 < out < 5 and inset < u < size - inset + 3:
                deep = out < -4 and 12 + max(0, out + 8) < u < size - 12 - max(0, out + 8)
                im.putpixel((x, y), (0, 0, 0, solids.CONTACT) if deep else draw.SHADOW)
            if view.kind == "side" and -4 <= out < 2 and any(abs(u - at) < 12 - max(0, out + 2) * 2 for at in m["wheels"]):
                im.putpixel((x, y), (0, 0, 0, solids.CONTACT))
    return im


def save_colors(im, name):
    for title, (base, glass, light, trim) in CAR_COLORS.items():
        paint = {solids.color(k): solids.color(v) for k, v in zip(BODY, DARK_BODY if title == "black" else tones(base))} | {solids.color(a): solids.color(b) for a, b in ((GLASS, glass), (GLASS_LIGHT, light), (GLASS_TRIM, trim))}
        out = Canvas(*im.size)
        out.im.putdata([paint.get(p, p) for p in im.get_flattened_data()])
        out.has_top = True
        out.save(f"{name}_{title}")


# ---------- Фонарь ----------

METAL = "2c2e30", "4a4d50", "606467", "777b7e", "8d9193", "a1a5a6"
BOWL, BOWL_LIT, HALO = "a9a48c", "ffe9b0", "ffd98a"


def tall_lamp():
    """Фонарь на бетонном столбе, 8,1 м: труба выносит плафон на метр вбок."""
    w, height, ground, x0, top = 96, 536, 530, 16, 468
    c, s = Canvas(w, height), Scene(w, height, ground)
    # Столб сужается кверху, левый и правый край отступают на разной высоте
    s.add(post(x0 + 0.3, 7, 7.4, 0, top, 5.4), CONCRETE_TONES, 0, picker(lambda x, h, d, n: [(x > 0, "77736c"), (x > x0 + 3, "66635d"), (h < 3, "5c5953")]))
    pipe = [(x0, top - 4, 7), (x0, top + 14, 7), (x0 + 5, top + 26, 7), (x0 + 15, top + 33, 7), (x0 + 42, top + 38, 7)]
    for a, b, r in zip(pipe, pipe[1:], (2.9, 2.9, 2.6, 2.3)):
        s.add(rod(a, b, r), METAL, 0, seam=False, merge="pipe")
    # Труба прижата к столбу двумя хомутами
    for h in (top - 9, top - 20):
        s.add(post(x0 + 0.3, 7, 6.6, h - 1.5, h + 1.5), METAL, -0.5)
    cx, ch = x0 + 56, top + 39
    head = lambda x, h, d: (np.sqrt(((x - cx) / 19) ** 2 + ((h - ch) / 6.5) ** 2 + ((d - 7) / 9) ** 2) - 1) * 7
    s.add(head, METAL, 0.3)
    s.add(rod((cx - 23, ch - 1.4, 7), (cx - 16, ch - 0.4, 7), 3), METAL, -0.6)
    bowl = lambda x, h, d: np.maximum((np.sqrt(((x - cx - 1) / 14) ** 2 + ((h - ch + 1) / 13) ** 2 + ((d - 7) / 7) ** 2) - 1) * 7, h - ch + 1.5)
    s.add(bowl, tuple(tones(BOWL)), 1.6)
    im = finish(c, s, None, under=ground_shadow((w, height), (x0 + 4, ground - 4, 14, 5)), back=20, skirt=0)
    c.im, c.px = im, im.load()
    pole_details(c, x0, ground, top)
    c.save("lamppost_tall")
    lit = Canvas(w, height)
    for y in range(height):
        for x in range(w):
            if s.ident[y, x] == len(s.parts) - 1:
                lit.dot(x, y, BOWL_LIT if im.getpixel((x, y)) != solids.color(tones(BOWL)[0]) else HALO)
    lit.save("lamppost_tall_glow", flat="свечение плафона")


def pole_details(c, x0, ground, top):
    """Торец столба, дверца ввода и объявление с отрывными телефонами."""
    cap = ground - top - 6
    for y in range(cap - 5, cap + 4):
        for x in range(x0 - 7, x0 + 8):
            far = math.hypot((x + 0.5 - x0 - 0.3) / 6, (y + 0.5 - cap) / 3.4)
            is_pipe = x0 - 3 <= x <= x0 + 2 and y < cap
            if not is_pipe and far <= 1:
                c.dot(x, y, "8a867e" if far <= 0.72 or y >= cap else "35322f")
            elif not is_pipe and y < cap:
                c.dot(x, y, (0, 0, 0, 0))
    c.rect(x0 - 2, cap, x0 + 1, cap, METAL[1])
    c.rect(x0 + 2, cap - 1, x0 + 3, cap, "6d6961")
    # Дверца
    low = ground - 36
    c.rect(x0 - 4, low - 19, x0 + 3, low, "6f6b64")
    c.rect(x0 + 1, low - 19, x0 + 3, low, "605d57")
    c.rect(x0 - 4, low - 20, x0 + 3, low - 20, "4c4944")
    c.rect(x0 + 4, low - 19, x0 + 4, low, "4c4944")
    c.rect(x0 - 4, low + 1, x0 + 3, low + 1, "4c4944")
    c.rect(x0 + 1, low - 10, x0 + 2, low - 8, "35322f")
    # Объявление: одну полоску уже оторвали
    paper = ground - 111
    c.rect(x0 - 5, paper, x0 + 4, paper + 11, "c4c0b4")
    c.rect(x0 + 3, paper, x0 + 4, paper + 11, "a9a598")
    c.rect(x0 - 3, paper + 2, x0 + 2, paper + 3, "6f6c66")
    c.rect(x0 - 3, paper + 6, x0 + 2, paper + 6, "8f8b82")
    c.rect(x0 - 3, paper + 8, x0, paper + 8, "8f8b82")
    for x, size in ((-5, 4), (-4, 4), (-3, 0), (-2, 4), (-1, 4), (0, 0), (1, 1), (2, 1), (3, 0), (4, 4)):
        if size:
            c.rect(x0 + x, paper + 12, x0 + x, paper + 11 + size, "a9a598" if x > 2 else "c4c0b4")


# ---------- Мусорная площадка ----------

ZINC = tones("83898c")


def lidded(blue=False):
    """Контейнер художника с закрытой крышкой, исходник только читается."""
    im = find("garbage_box_1")
    px = im.load()
    # Мешок свисал через борт: борт и стенка берутся с соседнего места
    for y in range(34, 53):
        for x in range(60, 78):
            px[x, y] = px[x - 22, y]
    for y in range(42, 53):
        for x in range(66, 76):
            px[x, y] = px[x, 55]
    light, mid, low, line = "5a6340", "4f5838", "454d32", "343b25"
    c = Canvas(*im.size)
    c.im, c.px = im, px
    c.rect(8, 5, 83, 33, line)
    c.rect(9, 6, 82, 30, light)
    c.rect(9, 31, 82, 32, mid)
    # Два ребра жёсткости вдоль крышки и ручка у переднего края
    for x in (33, 57):
        c.rect(x, 7, x, 30, low)
        c.rect(x + 1, 7, x + 1, 30, "646e48")
    c.rect(39, 27, 52, 28, line)
    c.rect(39, 26, 52, 26, "6d7750")
    if blue:
        for x in range(im.width):
            for y in range(im.height):
                r, g, b, k = px[x, y]
                hue, sat, value = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
                if k == 255 and 0.15 < hue < 0.35 and sat > 0.2:
                    px[x, y] = tuple(round(v * 255) for v in colorsys.hsv_to_rgb(0.575, sat * 0.95, min(1, value * 1.08))) + (255,)
    return im


def trash_site():
    """Контейнеры на бетонной плите, с трёх сторон профлист высотой 1,6 м."""
    w, height, ground, deep, tall = 11 * CELL, 240, 234, 146, 106
    c, s = Canvas(w, height), Scene(w, height, ground)

    def slab(x, h, d, n):
        return [((n[1] > 0.6) & ((np.floor(x) == 118) | (np.floor(x) == 234)), "77736c")]
    s.add(box(3, w - 3, 0, 4, 0, deep + 4), CONCRETE_TONES, 0.2, picker(slab))
    waves = ribbed(8, start=2)
    s.add(box(10, w - 10, 8, tall, deep - 5, deep - 2), ZINC, 0, lambda x, h, d, n: np.where(n[2] < -0.6, waves(x, h, d, n), 0), casts=False)
    for x0 in (7, w - 11):
        s.add(box(x0, x0 + 4, 8, tall, 16, deep - 2), ZINC, 0, seam=False)
    for x0 in (6, w - 12):
        s.add(box(x0, x0 + 6, 4, tall + 3, 12, 18), METAL, 0)
    for x0 in (120, 226):
        s.add(box(x0, x0 + 5, 8, tall + 4, deep - 2, deep + 3), METAL, 0)
    left, low = 164, 72

    def notice(x, h, d, n):
        a, b = np.floor(x - left), np.floor(h - low)
        return [((b == 13) & (a > 3) & (a < 22), "57575a"), ((b == 9) & (a > 3) & (a < 19), "8b887f"), ((b == 6) & (a > 3) & (a < 21), "8b887f"), ((b == 3) & (a > 3) & (a < 14), "8b887f")]
    s.add(box(left, left + 27, low, low + 18, deep - 7, deep - 5), tones("b8b5a8"), 0, picker(notice))
    im = finish(c, s, None, back=deep + 8, skirt=8)
    for x0, near, box_im in ((22, 3, find("garbage_box_1")), (127, 0, lidded(True).transpose(Image.Transpose.FLIP_LEFT_RIGHT)), (240, 1, lidded())):
        im.alpha_composite(box_im, (x0, ground - 4 - 44 + 6 - box_im.height + near))
    out = Canvas(w, height)
    out.im, out.has_top = im, True
    out.save("trash_site")


# ---------- Низкая оградка ----------

FENCE_COLORS = {"green": "4a7560", "blue": "4c6c8a", "yellow": "a58a45"}
SECTION = 4 * CELL


def low_fence():
    """Сварная оградка палисадника высотой 55 см: столбик и две трубы. Звено в 4 клетки, столбик слева; отдельно последний столбик."""
    w, height, ground, sections = SECTION * 5, 44, 38, 3
    for name, base in FENCE_COLORS.items():
        c, s = Canvas(w, height), Scene(w, height, ground)
        # Сколы до ржавчины у сварки и там, где на трубу наступают
        chips = [(128, 133, 2, 5), (128, 131, 5, 7), (256, 259, 3, 6), (384, 389, 2, 4)]
        worn = picker(lambda x, h, d, n: [((x > a) & (x < b) & (h > low) & (h < high), "6f5140") for a, b, low, high in chips])
        paint = tones(base)
        for h in (17, 32):
            s.add(rod((8, h, 4), (w - 8, h, 4), 2.1), paint, 0, worn)
        for i in range(6):
            s.add(box(i * SECTION, i * SECTION + 5, 0, 33, 4.5, 9), paint, 0, worn)
        im = finish(c, s, None, under=rail_shadow(w, height, ground), back=14, skirt=7)
        for i in range(sections):
            part = Canvas(SECTION, height)
            part.im, part.has_top = im.crop((SECTION * (i + 1), 0, SECTION * (i + 2), height)), True
            part.save(f"low_fence_{name}_{i}")
        # Последний столбик: справа от него труб уже нет
        c, s = Canvas(CELL * 2, height), Scene(CELL * 2, height, ground)
        s.add(box(CELL, CELL + 5, 0, 33, 4.5, 9), paint, 0)
        for h in (17, 32):
            pipe = rod((CELL - 20, h, 4), (CELL + 20, h, 4), 2.1)
            s.add(lambda x, h, d, pipe=pipe: np.maximum(pipe(x, h, d), x - CELL - 5), paint, 0)
        im = finish(c, s, None, back=14, skirt=7)
        part = Canvas(CELL, height)
        part.im, part.has_top = im.crop((CELL, 0, CELL * 2, height)), True
        part.save(f"low_fence_{name}_end")


# ---------- Детские площадки ----------

# Стойки из клеёного бруса, щиты из крашеной фанеры. Цвета: щиты, кромки, крыша, борта горки
PLAY_COLORS = {"blue": ("456280", "863c35", "7a3a34", "a38642"), "green": ("587349", "94672f", "8f6434", "46677d")}
TIMBER, CAP = tones("a9824a"), tones("41566b")


def holed(front, x, h, r):
    """Круглое окошко в щите."""
    return minus(front, lambda a, b, d: np.hypot(a - x, b - h) - r)


def play_town():
    """Городок: башенка под крышей на высоте 1,2 м, слева лесенка, справа горка. Длина 4,3 м."""
    w, height, ground = 9 * CELL, 294, 286
    left, right, deck, near, far, top = 92, 162, 77, 6, 70, 168
    for name, (panel, trim, roof, side) in PLAY_COLORS.items():
        panel, trim, roof, side = (tones(k) for k in (panel, trim, roof, side))
        c, s = Canvas(w, height), Scene(w, height, ground)
        for x0 in (left, right - 7):
            for d in (near, far - 7):
                # Задние стойки чуть сдвинуты внутрь, иначе передние закрывают их целиком
                x = x0 if d == near else x0 + (9 if x0 == left else -9)
                s.add(box(x, x + 7, 5, top if d == near else deck, d, d + 7), TIMBER, 0 if d == near else -0.6)
                s.add(box(x - 0.5, x + 7.5, 0, 7, d - 0.5, d + 7.5), CAP, 0 if d == near else -0.6)
        # Настил и балка под ним
        s.add(box(left, right, deck - 4, deck, near + 1, far - 1), TIMBER, -1, lambda x, h, d, n: np.where((n[1] > 0.6) & (np.mod(np.floor(d), 13) == 6), -1, np.where(n[1] > 0.6, 0, 1)))
        s.add(box(left + 7, right - 7, deck - 8, deck - 1, near + 1, near + 5), trim, 0)
        # Передний и задний щит с окошками
        for d in (near + 2, far - 5):
            s.add(holed(box(left + 7, right - 7, deck + 3, deck + 42, d, d + 3), (left + right) / 2, deck + 24, 11), panel, 0)
            s.add(box(left + 7, right - 7, deck + 40, deck + 45, d - 1, d + 4), trim, 0)
        roof_on(s, left, right, near, far, top, panel, roof)
        stairs_to(s, 22, left, deck, near + 12, far - 12, side)
        path = chute(s, right, 268, deck, near + 13, far - 13, side)
        feet = [(x, ground - round(solids.DEPTH * d)) for x, d in ((left, near), (right - 7, near), (left + 9, far - 7), (right - 16, far - 7))] + [(254, ground - 17)]
        under = town_shadow((w, height), ground)
        im = finish(c, s, None, back=far + 12, skirt=10, under=under)
        press_feet(im, feet)
        drop_specks(im)
        c.save(f"play_town_{name}")


def town_shadow(size, ground):
    """Одна тень на весь городок: под башней по форме настила, под маршем и скатом уже."""
    im = Image.new("RGBA", size)
    for x0, y0, x1, y1, cut in ((28, ground - 49, 96, ground - 13, 5), (88, ground - 62, 172, ground + 1, 6), (164, ground - 49, 270, ground - 12, 7)):
        for x in range(x0, x1):
            for y in range(y0, y1):
                if min(x - x0, x1 - 1 - x) // 2 + min(y - y0, y1 - 1 - y) // 2 >= cut // 2:
                    im.putpixel((x, y), draw.SHADOW)
    return im


def press_feet(im, feet):
    """У каждой опоры тень гуще: видно, что она стоит на земле."""
    dark = (*draw.SHADOW[:3], draw.SHADOW[3] * 7 // 4)
    for x0, y0 in feet:
        for x in range(x0 - 1, x0 + 12):
            for y in range(y0 - 3, y0 + 3):
                if im.getpixel((x, y))[3] < 255 and (x < x0 + 11 or y < y0 + 2):
                    im.putpixel((x, y), dark)


def drop_specks(im, least=40):
    """Стирает обрывки тени, не связанные с большой."""
    faint = {(x, y) for x in range(im.width) for y in range(im.height) if 0 < im.getpixel((x, y))[3] < 255}
    while faint:
        part, queue = set(), [faint.pop()]
        while queue:
            x, y = queue.pop()
            part.add((x, y))
            for near in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if near in faint:
                    faint.remove(near)
                    queue.append(near)
        if len(part) < least:
            for at in part:
                im.putpixel(at, (0, 0, 0, 0))


def roof_on(s, left, right, near, far, top, panel, roof):
    """Вальмовая крыша из досок: четыре ската, короткий конёк вдоль экрана."""
    middle, cx, rise = (near + far) / 2, (left + right) / 2, 40
    deep, half = middle - near + 8, (right - left) / 2 + 9
    away = lambda x, d: np.maximum(np.abs(d - middle) / deep, (np.abs(x - cx) - half + deep) / deep)
    slope = lambda x, d: top + rise * (1 - np.maximum(away(x, d), 0))

    def planks(x, h, d, n):
        # Ряды досок одинаковой ширины на переднем скате, на боковых они продолжаются
        front = (np.abs(d - middle) / deep) >= (np.abs(x - cx) - half + deep) / deep
        value = np.where(front, 0, np.where(x < cx, 1, -0.9))
        return value - np.where(np.mod(np.floor((h - top) * 1.0), 10) == 9, 0.8, 0) * (h < top + rise - 4)
    s.add(lambda x, h, d: np.maximum.reduce([np.abs(x - cx) - half, slope(x, d) - 1 - h, h - slope(x, d) - 3, np.abs(d - middle) - deep]), roof, 0, planks)


def stairs_to(s, foot, x1, deck, near, far, side):
    """Лесенка с дощатыми ступенями и перилами."""
    steps = 6
    for d in (near, far - 4):
        s.add(lambda x, h, q, d=d: np.maximum.reduce([foot - x, x - x1 - 2, h - 2 - (x - foot + 6) * deck / (x1 - foot + 6), (x - foot - 8) * deck / (x1 - foot + 6) - h - 2, d - q, q - d - 4, -h]), side, 0)
        s.add(rod((foot + 6, 44, d + 2), (x1 + 1, deck + 36, d + 2), 2), side, 0.3)
        s.add(rod((foot + 6, 8, d + 2), (foot + 6, 44, d + 2), 2), side, 0)
    for i in range(steps):
        k = (i + 0.7) / steps
        at = foot + (x1 - foot) * k
        s.add(box(at - (2 if i == 0 else 6.6), at + 6, deck * k - 2.5, deck * k, near + 4, far - 4), TIMBER, 0.3)


def chute(s, x0, x1, deck, near, far, side):
    """Скат из нержавейки: круто, внизу полого. Борта фанерные."""
    def path(x):
        k = np.clip((x - x0) / (x1 - x0), 0, 1)
        return 15 + (deck - 15) * np.where(k < 0.8, 1 - k / 0.8 * 0.94, 0.06 * (1 - (k - 0.8) / 0.2))
    s.add(lambda x, h, d: np.maximum.reduce([x0 - 2 - x, x - x1, h - path(x), path(x) - 3.5 - h, near + 3 - d, d - far + 3]), STEEL, 0.4,
          picker(lambda x, h, d, n: [(n[1] > 0.3, STEEL[3]), ((n[1] > 0.3) & (np.abs(d - (near + far) / 2) < 5), STEEL[5]), ((n[1] > 0.3) & (d > far - 6), STEEL[2])]))
    for d in (near, far - 3):
        s.add(lambda x, h, q, d=d: np.maximum.reduce([x0 - 2 - x, x - x1, h - path(x) - 9, path(x) - 6 - h, d - q, q - d - 3]), side, 0.1)
        s.add(rod((x1 - 12, 0, d + 1.5), (x1 - 12, 10, d + 1.5), 2.2), CAP, 0, casts=False)
    return path


# Стойки, перекладины, щит, зацепы
CLIMB_COLORS = {"red": ("84403a", "a38642", "4c6680", "b08f3e"), "blue": ("456280", "a38642", "7d4038", "b9a873")}


def climber():
    """Рукоход на четырёх пролётах труб: слева скалодром на щите, справа лесенка, сверху перекладины. Длина 3,6 м, высота 2,2 м."""
    w, height, ground = 8 * CELL, 214, 206
    top, near, far = 138, 5, 61
    holds = ((32, 30, 4), (55, 24, 3), (73, 39, 4), (42, 56, 3), (62, 66, 4), (30, 84, 3), (77, 88, 3), (50, 98, 4), (69, 117, 3), (34, 120, 4))
    for name, (post_k, rung_k, panel_k, hold_k) in CLIMB_COLORS.items():
        posts, rungs, panel, hold = (tones(k) for k in (post_k, rung_k, panel_k, hold_k))
        c, s = Canvas(w, height), Scene(w, height, ground)
        feet = []
        for x0 in (14, 92, 188, 240):
            for d in (near, far):
                if d == far and x0 == 188:
                    continue
                # Крайние задние стойки расставлены наружу, средняя прямая и видна только у земли
                x = x0 if d == near else x0 + {14: -5, 240: 5}.get(x0, 0)
                s.add(rod((x, 0, d), (x0, top, d), 3.4), posts, 0 if d == near else -0.6)
                feet.append((x - 3, ground - round(solids.DEPTH * d)))
        for d in (near, far):
            s.add(rod((14, top, d), (240, top, d), 3.2), posts, 0.2)
        for x in range(112, 226, 18):
            s.add(rod((x, top, near), (x, top, far), 1.8), rungs, 0.2)
        for x in (14, 92, 240):
            s.add(rod((x, top, near), (x, top, far), 3), posts, 0)
        # Щит скалодрома между первыми стойками
        s.add(box(17, 89, 7, top - 3, near - 2, near + 2), panel, 0, picker(climb_wall(panel, holds, top)))
        for x, h, r in holds:
            s.add(lambda x1, h1, d, x=x, h=h, r=r: (np.sqrt(((x1 - x) / 1.3) ** 2 + (h1 - h) ** 2 + ((d - near + 2) / 0.8) ** 2) - r), hold, 0.1)
        for h in range(18, top - 10, 19):
            s.add(rod((188, h, near), (240, h, near), 1.8), rungs, 0)
        im = finish(c, s, None, back=far + 12, skirt=8, under=climb_shadow((w, height), ground))
        press_feet(im, feet)
        drop_specks(im)
        c.save(f"climber_{name}")


def climb_wall(panel, holds, top):
    """Щит из двух листов фанеры: стык, болты у стоек, тень от трубы и от зацепов, снизу затёрто ногами."""
    def marks(x, h, d, n):
        front = n[1] < 0.6
        x, h = np.floor(x), np.floor(h)
        out = [(front & (h < 26 + 2 * (x > 38) + 2 * (x > 66)), panel[2]), (front & (h > top - 14), panel[2]), (front & (h == 69), panel[1]), (front & (h == 68), panel[4])]
        for a, b in ((21, 14), (84, 14), (21, 62), (84, 62), (21, 76), (84, 76), (21, 118), (84, 118)):
            out.append((front & (np.abs(x - a) < 1) & (np.abs(h - b) < 1), panel[1]))
        for a, b, size in holds:
            out.append((front & (np.abs(x - a - 1) <= size) & (h < b) & (h >= b - size - 3), panel[1]))
        for a, b, long in ((44, 20, 7), (62, 14, 5), (27, 44, 6)):
            out.append((front & (h == b) & (x >= a) & (x < a + long), panel[4]))
        return out
    return marks


def climb_shadow(size, ground):
    """Полосы тени от щита, верхних труб и лесенки."""
    im = Image.new("RGBA", size)
    for x0, y0, x1, y1 in ((14, ground - 18, 100, ground - 3), (100, ground - 9, 186, ground - 3), (186, ground - 15, 248, ground - 4), (24, ground - 58, 238, ground - 52)):
        for x in range(x0, x1):
            for y in range(y0, y1):
                if min(x - x0, x1 - 1 - x) // 2 + min(y - y0, y1 - 1 - y) >= 2:
                    im.putpixel((x, y), draw.SHADOW)
    return im


def rail_shadow(w, height, ground):
    im = Image.new("RGBA", (w, height))
    for x in range(w):
        for y in (ground - 7, ground - 6):
            im.putpixel((x, y), draw.SHADOW)
    return im


THINGS = {**{f"car_{k}": (lambda k=k: car(k)) for k in CARS}, **{f"car_{k}_{v}": (lambda k=k, v=v: car(k, v)) for k in CARS for v in ("rear", "front")},
          "lamppost_tall": tall_lamp, "trash_site": trash_site, "low_fence": low_fence, "play_town": play_town, "climber": climber}

if __name__ == "__main__":
    draw.OUT = OUT
    if "--out" in sys.argv:
        at = sys.argv.index("--out")
        draw.OUT = sys.argv[at + 1]
        del sys.argv[at:at + 2]
    for name in sys.argv[1:] or THINGS:
        THINGS[name]()

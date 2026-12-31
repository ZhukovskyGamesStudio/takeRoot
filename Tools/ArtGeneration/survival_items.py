"""Выращивание и починка поселенцев, ловушка, приманка и след медведя.

Запуск из корня: python Tools/ArtGeneration/survival_items.py [имя ...]. Тела — solids.py, мелочь — pixels.py."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import pixels
from courtyard import FLAT, clean, drum, picker, rod, tones
from pixels import Sheet, any_of, oval, poly
from solids import DEPTH, Scene, box, minus, rod_d
from yard import WOOD_TONES, shade

OUT = os.environ.get("ITEMS_OUT", "Assets/Sprites/Generated")
STEEL = tones("8b8f93")
DARK = tones("4a4b50")
SOIL = "2a1d17", "35251d", "423026", "4e3a2e", "5a4436", "674f3f"
GREEN = "1f3d22", "2f5c2c", "3f7a33", "57983d", "78b64a"


def save(im, name, ground=None):
    low = 0 if ground is None else (im.height - ground) / im.height
    pixels.save(im, f"{OUT}/{name}.png", pivot=(0.5, round(low, 5)))


def find(name):
    for folder, _, files in os.walk("Assets/Sprites"):
        if name + ".png" in files:
            return Image.open(os.path.join(folder, name + ".png")).convert("RGBA")
    raise FileNotFoundError(name)


# ---------- Проращиватель ----------

def germinator():
    """Ящик с землёй на рейках, над ним плёнка на трёх дугах."""
    w, h, ground = 72, 70, 64
    s, rnd = Scene(w, h, ground), random.Random(7)
    x0, x1, d1 = 5, 67, 28
    s.board(x0, x1, 2, 12, 0, 3, WOOD_TONES, rnd, tone=0.3)
    s.board(x0, x1, 2, 12, d1 - 3, d1, WOOD_TONES, rnd, tone=0.3)
    for x in (x0, x1 - 3):
        s.board(x, x + 3, 2, 12, 3, d1 - 3, WOOD_TONES, rnd, along="d", tone=0.2)
    for x in (x0 + 4, x1 - 9):
        s.add(box(x, x + 5, 0, 2, 1, d1 - 1), WOOD_TONES, -1)
    spots = [(rnd.uniform(9, 63), rnd.uniform(4, 24)) for _ in range(16)]

    def clods(x, y, d, n):
        return [(np.hypot(x - a, (d - b) * 1.6) < 1.7, SOIL[5] if i % 2 else SOIL[2]) for i, (a, b) in enumerate(spots)]
    s.add(box(x0 + 3, x1 - 3, 1, 10, 3, d1 - 3), SOIL, 0, picker(clods), casts=False)
    im = clean(s.render())
    # Дуги из прута в торцах и посередине, плёнка натянута по ним
    layer = Sheet(w, h)
    row_at = lambda d: ground - 12 - DEPTH * d
    arc = [(d / 4, 24 * math.sqrt(max(0, 1 - ((d / 4 - d1 / 2) / (d1 / 2 - 1)) ** 2))) for d in range(4, (d1 - 1) * 4 + 1)]
    front, peak = round(row_at(1)), min(round(row_at(d) - up) for d, up in arc)
    for x in range(x0 + 1, x1 - 1):
        for y in range(peak, front + 1):
            t = (y - peak) / (front - peak)
            # К макушке плёнка ловит свет, к земле почти прозрачна
            layer.dot(x, y, (0xDC, 0xE8, 0xE6, 112 if t < 0.16 else 74 if t < 0.4 else 40 if t < 0.75 else 26))
    for a, b in ((22, 2), (27, 1), (54, 2), (59, 1)):
        for y in range(peak + 3, front - 8):
            for k in range(b):
                layer.dot(a + round((y - peak) * -0.5) + k, y, (0xF0, 0xF8, 0xF6, 130))
    for x in (x0 + 1, 35, x1 - 3):
        for y in range(peak, front + 3):
            layer.dot(x, y, "8d969b" if y > peak + 1 else "b9c0c3")
            layer.dot(x + 1, y, "5a6166")
    layer.row(peak - 1, x0 + 1, x1 - 2, "5a6166")
    save(im, "Survival/germinator_back", ground)
    # Росток ставится между слоями: передняя доска и плёнка рисуются поверх него
    rim = round(ground - 12 - DEPTH * 3)
    near = Image.new("RGBA", im.size)
    near.paste(im.crop((0, rim, w, h)), (0, rim))
    # Тень на полу уже есть в заднем слое
    near.putalpha(near.getchannel("A").point(lambda a: a if a == 255 else 0))
    near.alpha_composite(layer.image())
    save(near, "Survival/germinator_front", ground)
    im.alpha_composite(layer.image())
    save(im, "Survival/germinator", ground)


# ---------- Росток ----------

def mound(c, cy=33):
    cells = c.cells(oval(16, cy, 12, 5))
    for x, y in cells:
        u, v = (x + 0.5 - 16) / 12, (y + 0.5 - cy) / 5
        c.dot(x, y, SOIL[4] if v < -0.35 and u < 0.45 else SOIL[3] if v < 0.3 else SOIL[2])
    c.dots(SOIL[5], (9, cy - 3), (10, cy - 3), (20, cy - 2), (13, cy))
    c.dots(SOIL[1], (12, cy + 1), (21, cy + 1), (18, cy - 1))
    c.edge(cells, SOIL[1], SOIL[0], out=False)


def stem(c, x, top, low):
    c.col(x - 1, top, low, GREEN[0])
    c.col(x, top, low, GREEN[3])
    c.col(x + 1, top, low, GREEN[2])
    c.col(x + 2, top, low, GREEN[0])


def leaf(c, points, vein, ramp=GREEN):
    cells = c.fill(poly(*points), ramp[2])
    for x, y in cells:
        if (x, y - 1) not in cells:
            c.dot(x, y, ramp[3])
    c.line(vein, ramp[4])
    c.edge(cells, ramp[1], ramp[0])


def bud(c):
    """Бутон: зелёная чашечка, сверху белые кончики лепестков, между ними спящее лицо."""
    cells = c.fill(oval(16, 11.5, 7, 7.5), "f0c23a")
    for x, y in cells:
        side = abs(x - 15.5)
        if y < 7 + side * 0.35:
            c.dot(x, y, "f4f2ec" if (x + 1) % 4 else "b9bcc4")
        elif y > 16 - side * 0.3:
            c.dot(x, y, GREEN[2] if x > 16 else GREEN[3])
        elif x > 19:
            c.dot(x, y, "d99a26")
    c.edge(cells, "4d5a63", "26422a")
    c.dots("4a2c14", (11, 11), (12, 12), (13, 12), (14, 11), (17, 11), (18, 12), (19, 12), (20, 11), (15, 14), (16, 14))


def sprout(stage):
    c = Sheet(32, 40)
    mound(c)
    if stage == 0:
        # Росток выходит из земли петелькой, кончик ещё под землёй
        for a in range(0, 181, 3):
            for r, k in ((5.6, GREEN[0]), (4.6, GREEN[4] if 50 < a < 140 else GREEN[3]), (3.8, GREEN[3]), (3.1, GREEN[2]), (2.3, GREEN[0])):
                c.dot(math.floor(16 + r * math.cos(math.radians(a))), math.floor(31.5 - 1.5 * r * math.sin(math.radians(a))), k)
        c.dots(SOIL[1], (9, 32), (10, 32), (12, 32), (13, 32), (18, 32), (19, 32), (21, 32), (22, 32))
    if stage == 1:
        stem(c, 15, 18, 31)
        leaf(c, [(15, 20), (11, 14), (5, 13), (4, 16), (8, 20)], [(6, 15), (10, 17), (14, 19)])
        leaf(c, [(17, 20), (21, 14), (27, 13), (28, 16), (24, 20)], [(26, 15), (22, 17), (18, 19)])
    if stage == 2:
        stem(c, 15, 18, 31)
        leaf(c, [(15, 28), (10, 22), (5, 22), (5, 25), (10, 29)], [(6, 23), (10, 25), (14, 28)])
        leaf(c, [(17, 26), (21, 20), (27, 20), (27, 23), (23, 27)], [(26, 21), (22, 23), (18, 26)])
        bud(c)
    if stage == 3:
        stem(c, 15, 26, 32)
        leaf(c, [(15, 34), (9, 28), (3, 29), (4, 32), (9, 35)], [(5, 30), (9, 32), (14, 34)])
        leaf(c, [(17, 34), (22, 28), (29, 29), (28, 32), (23, 35)], [(27, 30), (22, 32), (18, 34)])
    im = c.image()
    if stage == 3:
        head = find("chamomileHead_Neutral").copy()
        close_eyes(head)
        im.alpha_composite(head, (2, 0))
    save(im, f"Survival/sprout_{stage}", 38)


def close_eyes(head):
    """Копия готовой головы: глаза закрыты дужкой, рот маленький."""
    px = head.load()
    inside = [(x, y) for x in range(8, 21) for y in range(9, 23) if px[x, y][3] == 255]
    dark = [p for p in inside if sum(px[p][:3]) < 260]
    line = min((px[p] for p in dark), key=lambda k: sum(k[:3]))
    light = [px[p] for p in inside if sum(px[p][:3]) >= 260]
    skin = max(set(light), key=light.count)
    # Белки глаз уходят вместе со зрачками
    white = [p for p in inside if 10 <= p[1] <= 17 and min(px[p][:3]) > 190]
    for p in dark + white:
        px[p] = skin
    for x0 in (9, 15):
        for x, y in ((x0, 14), (x0 + 1, 15), (x0 + 2, 15), (x0 + 3, 14)):
            px[x, y] = line
    for x in (13, 14):
        px[x, 19] = line


def sprout_withered():
    c = Sheet(32, 40)
    mound(c)
    old = "4a3a1a", "7a6428", "9c8234", "b89c44", "ceb562"
    # Стебель согнулся, верх свисает
    path = [(14, 31), (13, 22), (14, 17), (17, 14), (20, 14), (23, 18)]
    cells = set()
    for (xa, ya), (xb, yb) in zip(path, path[1:]):
        for i in range(21):
            x, y = xa + (xb - xa) * i / 20, ya + (yb - ya) * i / 20
            cells |= {(round(x) + a, round(y) + b) for a in (0, 1) for b in (0, 1)}
    for x, y in cells:
        c.dot(x, y, old[3] if (x + 1, y) in cells else old[2])
    c.edge({p for p in cells if p[1] < 30}, old[1], old[0])
    for x, y in cells:
        c.dot(x, y, old[3] if (x + 1, y) in cells else old[2])
    leaf(c, [(24, 18), (27, 21), (27, 27), (24, 29), (21, 25), (21, 20)], [(24, 20), (24, 24), (24, 27)], old)
    leaf(c, [(13, 23), (9, 22), (6, 26), (6, 31), (9, 30), (12, 26)], [(12, 24), (9, 25), (7, 29)], old)
    save(c.image(), "Survival/sprout_withered", 38)


# ---------- Стенд починки ----------

def repair_stand():
    """Низкий верстак 100 × 50 см: слева тиски, справа лампа на прищепке и моток провода, середина свободна."""
    w, h, ground = 72, 76, 70
    s, rnd = Scene(w, h, ground), random.Random(4)
    for x in (6, 62):
        for d in (2, 22):
            s.add(box(x, x + 4, 0, 20, d, d + 4), DARK)
    s.add(box(8, 64, 5, 7, 22, 25), DARK, -0.5)
    for k in range(3):
        s.board(3, 69, 20, 24, k * 9.5, k * 9.5 + 9.5, WOOD_TONES, rnd, tone=(0.3, -0.1, 0.2)[k])

    def worn(x, y, d, n):
        """Рабочая плита: царапины вразнобой и пятно масла."""
        scratch = [(np.abs((d - b) - (x - a) * 0.5) < 0.5) & (x > a) & (x < a + long) for a, b, long in ((26, 18, 5), (38, 9, 4), (43, 17, 4), (30, 7, 3))]
        return [(k, "8b9299") for k in scratch] + [(np.hypot(x - 46, (d - 7) * 1.6) < 2.4, "565b61")]
    s.add(box(21, 51, 24, 25, 3, 25), tones("70767c"), 0, picker(worn))
    iron = tones("5f6b78")
    s.add(box(7, 17, 24, 27, 5, 13), iron)
    s.add(box(7, 17, 27, 32, 5, 7.5), iron, 0.2)
    s.add(box(7, 17, 27, 32, 11.5, 14), iron, 0.2)
    s.add(rod_d(12, 29, 1.2, 1, 6), STEEL)
    s.add(rod((8.5, 29, 1), (15.5, 29, 1), 0.9), STEEL)
    s.add(minus(drum(60, 7, 6, 24, 28), drum(60, 7, 2.6, 24, 29)), tones("a0603c"), 0, picker(lambda x, y, d, n: [((n[1] < 0.5) & (np.floor(y) % 2 == 0), "6b3b24")]))
    # Лампа зажата за задний край стола
    s.add(box(57, 62, 20, 28, 24, 29), DARK)
    s.add(rod((59, 28, 27), (62, 42, 27), 1.3), DARK, merge="arm")
    s.add(rod((62, 42, 27), (54, 49, 22), 1.3), DARK, merge="arm")
    red = tones("8c4a3c")
    s.add(drum(52, 20, 8, 42, 49, 2.6), red)
    save(clean(s.render()), "Survival/repair_stand", ground)


# ---------- Искра ремонта ----------

SPARKS = ("""
............
............
............
.....2......
.....1......
...21312....
.....1......
.....2......
............
............
............
............
""", """
............
.....2......
..2..2...2..
...2.1..2...
....1312....
.221333122..
....2131....
...2..1.2...
..2...2..2..
......2.....
............
............
""", """
.....2......
............
.1...1....2.
.......2....
....2.......
2.1..3...1.2
.........2..
...2........
.2.....1..1.
.....2......
......2.....
............
""", """
............
.2........2.
............
......2.....
............
2..........2
............
............
.2..2....2..
............
......2.....
............
""")


def spark(i):
    c = Sheet(12, 12)
    ink = {"1": "e4f4ff", "2": "8fc4f2", "3": "ffffff"}
    for y, line in enumerate(SPARKS[i].split()):
        for x, k in enumerate(line):
            if k in ink:
                c.dot(x, y, ink[k])
    pixels.save(c.image(), f"{OUT}/Survival/spark_{i}.png")


# ---------- Охота на медведя ----------

def bait():
    """Миска с мёдом и двумя сухарями."""
    w, h, ground = 36, 34, 30
    s = Scene(w, h, ground)
    cx, cd = 18, 12
    s.add(minus(drum(cx, cd, 9, 0, 8, 14), drum(cx, cd, 7, 1, 9, 12)), tones("7b6a5a"), 0.3)
    honey = "6e3c10", "8f5215", "b06d1c", "d08c28", "e3a83c", "f3cc6a"

    def shine(x, y, d, n):
        a, b = x - cx, (d - cd) / FLAT
        return [(np.ones(x.shape, bool), honey[3]), (np.hypot(a, b + 3) > 10.5, honey[2]), ((np.floor(d * DEPTH) == math.floor((cd - 3) * DEPTH)) & (a > -8) & (a < -2), honey[5])]
    s.add(drum(cx, cd, 7, 1, 6, 11), honey, 0, picker(shine), casts=False, seam=False)
    im = clean(s.render())
    c = Sheet(w, h)
    crumb = "d9b377", "c49a5c"
    for points in ([(12, 4), (17, 2), (20, 12), (14, 13)], [(21, 6), (26, 6), (25, 14), (20, 13)]):
        cells = c.fill(poly(*points), crumb[0])
        for x, y in cells:
            if (x + 1, y) not in cells or (x + 2, y) not in cells:
                c.dot(x, y, crumb[1])
        c.edge(cells, "7d5427", "543616")
    c.dots(crumb[1], (15, 6), (16, 9), (22, 9))
    im.alpha_composite(c.image())
    save(im, "Danger/bait", ground)


def trap(is_sprung):
    """Настил 150 × 150 см над ямой. Взведён: доски под листьями. Сработал: доски переломились, над ямой провисла сеть."""
    w, h, ground = 100, 104, 98
    s, rnd = Scene(w, h, ground), random.Random(12)
    x0, x1, d1 = 3, 97, 104
    old = tones("7a6247")
    s.board(x0, x1, 0, 4, 0, 6, WOOD_TONES, rnd, tone=0.3)
    s.board(x0, x1, 0, 4, d1 - 6, d1, WOOD_TONES, rnd, tone=0.3)
    for x in (x0, x1 - 6):
        s.board(x, x + 6, 0, 4, 6, d1 - 6, WOOD_TONES, rnd, along="d", tone=0.1)
    x, planks = x0 + 6, []
    while x < x1 - 7:
        wide = min(rnd.choice((8, 9, 10)), x1 - 6 - x)
        planks.append((x, wide))
        if not is_sprung:
            s.board(x, x + wide, 0, rnd.choice((2, 2.6)), 6, d1 - 6, old, rnd, along="d", marks=2, wear=0.5)
        x += wide
    im = clean(s.render(skirt=5))
    top, low = round(ground - 4 - DEPTH * (d1 - 6)), round(ground - DEPTH * 6) - (5 if is_sprung else 0)
    c = Sheet(w, h)
    if is_sprung:
        # Яма: дальняя стенка земляная, ниже темнота
        for y in range(top + 1, low + 1):
            for x in range(x0 + 6, x1 - 6):
                t = y - top
                c.dot(x, y, SOIL[3] if t < 7 + (x // 5) % 3 else SOIL[2] if t < 16 + (x // 7) % 3 else SOIL[1] if t < 26 + (x // 4) % 2 else "1d1511")
        for (x, wide), far, near in zip(planks, (20, 27, 0, 14, 0, 0, 24, 17, 22, 12), (9, 0, 12, 0, 7, 0, 0, 13, 6, 10)):
            for from_top, long in ((True, far), (False, near)):
                for k in range(wide * (long > 0)):
                    end = long + (0, 2, 1, 3, 2, 4, 1, 0, 2, 1)[k]
                    for t in range(end):
                        tone = old[0] if k in (0, wide - 1) or t == end - 1 else old[4] if k == 1 else old[3] if k < wide - 3 else old[2]
                        c.dot(x + k, top + 1 + t if from_top else low - t, shade(tone, 1 if t < end * 0.4 else 0.82 if t < end * 0.75 else 0.66))
        net(c, x0 + 6, x1 - 7, top, low)
    else:
        # Настил притрушен листьями, по нему разложена петля
        leaves = "8a7a35", "a5934a", "6e6029", "8a5a2c", "5f7036"
        shapes = ((0, 0), (1, 0), (1, 1), (2, 1)), ((0, 1), (1, 1), (1, 0), (2, 0)), ((0, 0), (1, 0), (2, 0), (1, 1))
        for _ in range(58):
            x, y = round(rnd.uniform(x0 + 9, x1 - 12)), round(rnd.uniform(top + 5, low - 5))
            k = rnd.choice(leaves)
            c.dot(x + 1, y + 2, "3f2f20")
            for a, b in rnd.choice(shapes):
                c.dot(x + a, y + b, k)
        loop(c, 50, (top + low) // 2, 32, 27, low)
    im.alpha_composite(c.image())
    save(im, "Danger/trap_sprung" if is_sprung else "Danger/trap_set", ground)


def loop(c, cx, cy, rx, ry, low):
    """Петля из верёвки лежит на досках, конец уходит через ближний брус к зрителю."""
    ring = [(round(cx + rx * math.cos(math.radians(a))), round(cy + ry * math.sin(math.radians(a)))) for a in range(0, 360)]
    tail = [(cx + round(2 * math.sin(k / 5)), cy + ry + k) for k in range(0, low + 6 - cy - ry)]
    for points in (ring, tail):
        for x, y in points:
            c.dots("3a2d1e", (x, y + 2), (x + 1, y + 2))
    for points in (ring, tail):
        for i, (x, y) in enumerate(points):
            c.dots("c2ab7e" if i // 3 % 2 else "a48d62", (x, y), (x + 1, y))
            c.dots("8a744c", (x, y + 1), (x + 1, y + 1))
    c.rect(cx - 2, cy + ry - 1, cx + 3, cy + ry + 3, "8a744c")
    c.rect(cx - 1, cy + ry - 1, cx + 2, cy + ry + 1, "c2ab7e")


def net(c, x0, x1, top, low):
    """Сеть привязана к раме по краям и провисает в яму."""
    for k in range(1, 9):
        at = k / 9
        for i in range(401):
            u = i / 400
            sag = 10 * math.sin(math.pi * u) * math.sin(math.pi * at)
            c.dot(round(x0 + (x1 - x0) * u), round(top + 2 + (low - top - 6) * at + sag), "b29c70")
            sag = 10 * math.sin(math.pi * u) * math.sin(math.pi * at)
            c.dot(round(x0 + (x1 - x0) * at), min(low, round(top + 1 + (low - top - 1) * u + sag)), "8f7950")


def bear_track(is_side=False):
    """Отпечаток передней лапы: широкая подушка, пять пальцев дугой, впереди точки когтей. Грязь полупрозрачная.
    Боковой след смотрит вправо: пальцы сбоку, а по высоте он сплюснут, потому что лежит на земле."""
    c = Sheet(32, 32)
    mud, deep = (0x35, 0x25, 0x1A, 150), (0x24, 0x18, 0x10, 190)
    if is_side:
        pad = any_of(oval(13, 16, 4, 5.5), oval(11.5, 13.5, 3.5, 3), oval(11.5, 18.5, 3.5, 3))
        toes = [oval(16.5, 8.5, 2, 1.5), oval(20, 11.5, 2, 1.5), oval(21.5, 16, 2, 1.5), oval(20, 20.5, 2, 1.5), oval(16.5, 23.5, 2, 1.5)]
        claws = ((20, 7), (23, 11), (25, 15), (23, 20), (20, 24))
    else:
        pad = any_of(oval(16, 19.5, 6.5, 3.5), oval(13.5, 21, 3.5, 3), oval(18.5, 21, 3.5, 3))
        toes = [oval(7.5, 16, 1.5, 2), oval(11, 13, 1.5, 2), oval(16, 11.5, 1.5, 2), oval(21, 13, 1.5, 2), oval(24.5, 16, 1.5, 2)]
        claws = ((6, 12), (10, 9), (15, 7), (21, 9), (25, 12))
    for shape in (pad, *toes):
        cells = c.fill(shape, mud)
        for x, y in cells:
            if (x, y - 1) not in cells:
                c.dot(x, y, deep)
    for i, (x, y) in enumerate(claws):
        # Крайние когти короче
        is_long = i in (1, 2, 3)
        c.rect(x, y, x + int(is_side and is_long), y + int(not is_side and is_long), mud)
    pixels.save(c.image(), f"{OUT}/Danger/bear_track{'_side' if is_side else ''}.png")


def bear_claw():
    """Взмах лапы: четыре светлые полосы, сверху вниз и вперёд, к концам сходят на нет."""
    c = Sheet(40, 40)
    for k in range(4):
        for i in range(27):
            u = i / 26
            x = round(4 + k * 7 + 12 * math.sin(u * 1.5) - 3 * u)
            y = round(4 + k * 1.5 + 29 * u)
            wide = 1 + int(0.2 < u < 0.8) + int(0.35 < u < 0.65 and k in (1, 2))
            for n in range(wide):
                c.dot(x + n, y, "fff6e0" if n == 0 else "e0b890")
    pixels.save(c.image(), f"{OUT}/Danger/bear_claw.png")


def bear_mark():
    """Значок берлоги: морда медведя на тёмной плашке с жёлтой каймой."""
    c = Sheet(26, 26)
    ring = c.fill(oval(13, 13, 12, 12), "e2b23c")
    c.edge(ring, "2a2119", "2a2119")
    c.fill(oval(13, 13, 10, 10), "2b2723")
    fur, low, line = "9a6b41", "7c5232", "1d1511"
    ears = any_of(oval(6.5, 7.2, 3, 3), oval(19.5, 7.2, 3, 3))
    face = any_of(ears, oval(13, 13.5, 7.5, 6.8))
    cells = c.fill(face, fur)
    for x, y in cells:
        if abs(x - 12.5) + (y - 13) * 1.2 > 8.5:
            c.dot(x, y, low)
    c.rect(6, 6, 7, 7, "4c3020")
    c.rect(18, 6, 19, 7, "4c3020")
    c.fill(oval(13, 16.8, 4, 3.2), "d3ac74")
    c.rect(11, 14, 14, 15, line)
    c.rect(12, 16, 13, 16, line)
    c.dots(line, (12, 17), (13, 17), (11, 18), (14, 18))
    c.rect(8, 11, 9, 12, line)
    c.rect(16, 11, 17, 12, line)
    pixels.save(c.image(), f"{OUT}/Danger/Bear/bear_mark.png")


ITEMS = {"germinator": germinator, **{f"sprout_{i}": (lambda i=i: sprout(i)) for i in range(4)}, "sprout_withered": sprout_withered,
         "repair_stand": repair_stand, **{f"spark_{i}": (lambda i=i: spark(i)) for i in range(4)},
         "bait": bait, "trap_set": lambda: trap(False), "trap_sprung": lambda: trap(True), "bear_track": bear_track, "bear_track_side": lambda: bear_track(True), "bear_mark": bear_mark, "bear_claw": bear_claw}

if __name__ == "__main__":
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()

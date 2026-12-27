"""Следы жизни во дворе: цветник под окнами, вкопанные покрышки, клумба в покрышке, доски, пень.
Запуск из корня: python Tools/ArtGeneration/yard_life.py [папка]"""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import solids
from solids import Scene, box, minus, post, rod_d, union
from trees import Tree, color

OUT = "Assets/Sprites/Generated/Yard"
CELL = 32
OAK = "2e1f12", "44301d", "563e24", "6b4b2d", "835e38", "94693f"
GREY = "2f2a26", "4a433c", "5f564c", "766b5e", "8b7f70", "9c9080"
RUBBER = "17171a", "232327", "2e2e33", "3a3a40", "47474d", "55555b"
PAINTS = {"blue": ("22323c", "31505f", "3f6678", "4e7a8d", "6591a2", "7ba4b2"), "yellow": ("4a3a17", "766026", "93792f", "ab9040", "c0a655", "cdb76c"),
          "white": ("4b4844", "7c7670", "98918a", "b0a9a1", "c5beb5", "d3ccc3"), "red": ("3f1f1b", "66312a", "7f4136", "965145", "a96659", "b87b6d")}
SOIL = "24120a", "311a0e", "3d2415", "4a2e1c", "573826"


# ---------- Цветник ----------

def soil(im, ground, deep, rnd):
    """Вскопанная полоса без бордюра. По краям рисунка земля одной высоты, чтобы соседние полосы сходились."""
    px = im.load()

    def edge(reach):
        """Длинные пологие уступы, у краёв рисунка ноль."""
        steps, level = [], 0
        while len(steps) < im.width:
            steps += [level] * rnd.randint(7, 13)
            level = max(0, min(reach, level + rnd.choice((-1, 1))))
        return [0 if min(x, im.width - 1 - x) < 6 else min(s, min(x, im.width - 1 - x) // 6) for x, s in enumerate(steps[:im.width])]
    up, down = edge(3), edge(2)
    for x in range(im.width):
        for y in range(ground - deep + up[x], ground + 1 - down[x]):
            px[x, y] = color(SOIL[1 if y > ground - 3 - down[x] else 2])
    for _ in range(im.width // 6):
        x, y = rnd.randint(1, im.width - 6), rnd.randint(ground - deep + 5, ground - 6)
        for i in range(rnd.randint(2, 4)):
            px[x + i, y] = color(SOIL[3])
            px[x + i, y + 1] = color(SOIL[1])
    # Редкие пучки травы заходят на землю
    for y in (ground, ground - deep + 5):
        for _ in range(3):
            tuft(px, rnd.randint(8, im.width - 12), y, rnd)


def tuft(px, x, y, rnd):
    """Пучок: травинки разной высоты от одного места."""
    for i, tall in enumerate(rnd.sample((2, 3, 4, 5, 6), 4)):
        for j in range(tall):
            px[x + i * 2 // 1 - (1 if j > 2 and i == 0 else 0) + (1 if j > 2 and i == 3 else 0), y - j] = color(("3d4f16", "506521", "5b742c", "69893c")[min(3, j // 2 + i % 2)])


def head(px, x, y, shape, tones):
    for j, line in enumerate(shape):
        for i, k in enumerate(line):
            if k != ".":
                px[x - len(line) // 2 + i, y - len(shape) // 2 + j] = color(tones[k])


GOLD = {"l": "e2bf56", "m": "c99c34", "d": "94701f"}
ORANGE = {"l": "d99a4e", "m": "bd7230", "d": "85481d"}
PINK = {"l": "cf9ab0", "m": "b0718d", "d": "7f4a63"}
WHITE = {"l": "ded8ce", "m": "b9b2a8", "d": "8c857c"}
VIOLET = {"l": "a08fc0", "m": "7c6a9f", "d": "574a75"}
BALL = (".ll.", "llmm", "lmmd", ".dd.")
SMALL = (".l.", "lmd", ".d.")
DOME = (".lllm.", "llmlmm", "lmlmmd", ".mdmd.")
# Те же цветы мельче, сбоку и бутоном: одинаковых подряд не бывает
SMALLER = {BALL: (".l.", "lmd", ".d."), DOME: (".ll.", "lmmd", ".md."), SMALL: ("lm", "md")}
BUD = ("l", "d")


class Bush(Tree):
    """Мелкий куст: лист мельче, чем у дерева, а тень по краю зубчатая."""

    def patch(self, mask, tone, only=None, spacing=3):
        """Пятно одного тона с краем из листьев."""
        ys, xs = np.where(mask)
        self.leaf[ys, xs] = tone
        inner = mask & np.roll(mask, 1, 0) & np.roll(mask, -1, 0) & np.roll(mask, 1, 1) & np.roll(mask, -1, 1)
        edge = list(zip(*np.where(mask & ~inner)))
        self.rnd.shuffle(edge)
        taken = np.zeros(mask.shape, bool)
        for y, x in edge:
            if not taken[max(0, y - spacing):y + spacing, max(0, x - spacing):x + spacing].any():
                taken[y, x] = True
                self.stamp(x, y, tone, only)

    def clump(self, cx, cy, rx, ry, bright=0.0, top=4):
        """Ярус кроны: светлый верх, тёмный низ. Под ним тень на том, что ниже."""
        yy, xx = np.mgrid[0:self.h, 0:self.w] + 0.5
        phase, wave = self.rnd.uniform(0, 6), self.rnd.uniform(0.05, 0.09)
        angle = np.arctan2(yy - cy, xx - cx)
        bump = 1 + wave * np.sin(angle * 5 + phase) + wave * 0.6 * np.sin(angle * 9 + phase * 2)
        u, v = (xx - cx) / rx / bump, (yy - cy) / ry / bump
        body = u * u + v * v < 1
        # Граница тени и света зубчатая, из листьев по четыре-пять пикселей, а не дуга
        columns = np.repeat([self.rnd.uniform(-1, 1) for _ in range(self.w // 4 + 1)], 4)[:self.w]
        rows = np.repeat([self.rnd.uniform(-1, 1) for _ in range(self.h // 5 + 1)], 5)[:self.h]
        leaf = (np.arange(self.w) % 4)[None, :] * 1.3 - 2 + columns[None, :] * 4
        a, b = u + (rows[:, None] * self.side + (np.arange(self.h) % 5)[:, None] - 2) / rx, v + leaf / ry
        under = (a * a + (b - 0.36) ** 2 < 1.0) & ~body & (self.leaf > 1)
        self.leaf[under] -= 1
        self.patch(body, 1)
        body = body | (self.leaf > 0) & (u * u + v * v < 1.15)
        slope = v + 0.28 * u + 0.05 * np.sin(xx / 7 + phase) - bright
        for tone, limit in ((2, 0.5), (3, 0.05), (4, -0.4)):
            if tone > top:
                continue
            spot = (slope < limit) & (a * a + b * b < 0.9)
            self.patch(spot & body if self.side > 5 else spot, tone, body, 4)
        # Одинокие листья на границе света: по два-три рядом
        for tone, low, high in ((2, 0.55, 0.85), (3, 0.12, 0.45), (4, -0.33, 0.0)):
            if tone > top:
                continue
            for _ in range(max(1, int(rx * ry / 330))):
                side, down = self.rnd.uniform(-0.75, 0.75), self.rnd.uniform(low, high)
                y, x = int(cy + ry * (down - 0.28 * side + bright)), int(cx + rx * side)
                if side * side + ((y - cy) / ry) ** 2 < 0.8:
                    self.stamp(x, y, tone, body)
                    for k in range(self.rnd.randint(1, 3)):
                        self.stamp(x + 5 * (k + 1), y + (2, -1, 2)[k], tone, body)


def grow(im, x, ground, wide, tall, tones, heads, shape, flower, rnd, stems=False):
    """Куст: масса листьев из того же листа, что у деревьев. Цветы разбросаны по верхней половине, часть за листьями."""
    t = Bush(im.width, im.height, rnd.randint(0, 9999), tones, tones)
    t.clump(x, ground - tall * 0.45, wide / 2, tall * 0.47, 0.05)
    if tall < 20:
        low = Bush(im.width, im.height, rnd.randint(0, 9999), tones, tones)
        low.clump(x, ground - 5, wide * 0.42, 6, -0.2)
        im.alpha_composite(low.render())
    im.alpha_composite(t.render())
    px = im.load()
    if tall >= 20:
        # Снизу куст редкий: между листьями тёмные стебли
        for i in range(5):
            sx = round(x + (i - 2) * wide * 0.13 + rnd.uniform(-1, 1))
            for j in range(rnd.randint(4, 7)):
                y = round(ground - tall * 0.08) - j + 2
                if 0 <= sx < im.width:
                    px[sx, y] = color("33251a")
    leaf = Bush(im.width, im.height, rnd.randint(0, 9999), tones, tones)
    places = []
    for i in range(heads * 40):
        if len(places) == heads:
            break
        u, v = rnd.uniform(-0.8, 0.8), rnd.uniform(-0.95, 0.1)
        hx, hy = round(x + u * wide / 2), round(ground - tall * 0.45 + v * tall * 0.47)
        if u * u + v * v < 1 and 4 < hx < im.width - 5 and all((hx - a) ** 2 + ((hy - b) * 1.3) ** 2 > (wide / 5) ** 2 for a, b in places):
            places.append((hx, hy))
    for i, (hx, hy) in enumerate(sorted(places, key=lambda q: q[1])):
        k = i % 4
        if stems and k == 0:
            # Один-два стебля выше куста
            lift = rnd.randint(4, 9)
            for y in range(hy - lift, hy):
                px[hx, y] = color(tones[1])
            hy -= lift
        head(px, hx, max(4, hy), shape if k in (0, 2) else SMALLER[shape] if k == 1 else BUD if len(shape) > 3 else shape, flower)
        if k == 2:
            leaf.stamp(hx + 2, hy + 3, 3)
            leaf.stamp(hx - 2, hy + 3, 2)
    for y, xx in zip(*np.where(leaf.leaf > 0)):
        if px[int(xx), int(y)][3]:
            px[int(xx), int(y)] = color(tones[leaf.leaf[y, xx]])


LEAFY = "2f3f17", "41561f", "55702c", "69863a", "7f9b4c"
COLD = "2b3d22", "3c5530", "4f6d3f", "648350", "7c9a66"


def round_end(im, ground, deep, side, rnd):
    """Конец клумбы: край земли уступами, углы скруглены, поверх заходит трава."""
    px, y, jag = im.load(), ground - deep, []
    while len(jag) < deep + 1:
        jag += [rnd.choice((1, 2, 2, 3, 4))] * rnd.randint(3, 6)
    for i in range(deep + 1):
        corner = (7, 5, 3, 2, 1, 1)[min(i, deep - i)] if min(i, deep - i) < 6 else 0
        for x in range(jag[i] + corner):
            px[im.width - 1 - x if side else x, y + i] = (0, 0, 0, 0)
    for at in (9, 20, 29):
        x = rnd.randint(2, 4)
        tuft(px, im.width - 8 - x if side else x, y + at + rnd.randint(-1, 1), rnd)


def flower_strip(number, ends=0):
    """ends: 1 — клумба кончается слева, 2 — справа. Там кусты отступают от края, а земля сходит на нет."""
    width, height, ground = 3 * CELL, 84, 78
    rnd = random.Random(40 + number)
    im = Image.new("RGBA", (width, height))
    soil(im, ground, 34, rnd)
    for side in (0, 1):
        if ends >> side & 1:
            round_end(im, ground, 34, side, random.Random(70 + number * 2 + side))
    from_left, from_right = 6 * (ends & 1), 6 * (ends >> 1)

    def plant(target, x, *rest):
        grow(target, round(from_left + x * (width - from_left - from_right) / width), *rest)
    back, middle, front = ground - 24, ground - 13, ground - 3
    if number == 0:     # золотые шары
        plant(im, 24, back, 42, 40, LEAFY, 6, BALL, GOLD, rnd, True)
        plant(im, 66, back + 2, 46, 34, LEAFY, 6, BALL, GOLD, rnd, True)
        plant(im, 18, front - 3, 28, 15, COLD, 0, SMALL, GOLD, rnd)
        plant(im, 50, front, 24, 15, LEAFY, 4, SMALL, ORANGE, rnd)
        plant(im, 78, front - 2, 26, 16, LEAFY, 4, SMALL, ORANGE, rnd)
    elif number == 1:   # флоксы
        plant(im, 20, back + 2, 38, 34, COLD, 4, DOME, PINK, rnd)
        plant(im, 56, back, 36, 38, COLD, 4, DOME, WHITE, rnd)
        plant(im, 82, back + 4, 24, 30, COLD, 3, DOME, PINK, rnd)
        plant(im, 34, front - 2, 30, 16, LEAFY, 5, SMALL, VIOLET, rnd)
        plant(im, 72, front - 2, 30, 16, COLD, 0, SMALL, GOLD, rnd)
    elif number == 2:   # флокс, папоротник и бархатцы
        plant(im, 70, back, 44, 36, COLD, 5, DOME, PINK, rnd)
        plant(im, 24, middle - 6, 38, 20, COLD, 0, SMALL, GOLD, rnd)
        plant(im, 20, front, 26, 14, LEAFY, 5, SMALL, GOLD, rnd)
        plant(im, 47, front - 8, 22, 13, LEAFY, 4, SMALL, ORANGE, rnd)
        plant(im, 80, front, 24, 14, LEAFY, 4, SMALL, GOLD, rnd)
    else:               # половина вскопана, растёт что взошло
        plant(im, 76, back + 2, 34, 32, LEAFY, 4, BALL, GOLD, rnd, True)
        plant(im, 34, middle, 26, 14, COLD, 0, SMALL, GOLD, rnd)
        plant(im, 58, front - 2, 22, 13, LEAFY, 3, SMALL, VIOLET, rnd)
        plant(im, 13, back + 4, 22, 21, COLD, 3, DOME, WHITE, rnd)
        plant(im, 12, front - 3, 15, 9, LEAFY, 0, SMALL, GOLD, rnd)
    return im


# ---------- Покрышки ----------

def tread(cx, ch, radius, bare=()):
    """Короткие канавки в два ряда вразбежку, кромка между протектором и боком, облезшая краска: (угол, размах, где)."""
    def mark(x, h, d, n):
        out = np.zeros(x.shape)
        angle = np.arctan2(h - ch, x - cx)
        rim = np.hypot(x - cx, h - ch)
        on_tread = (n[2] > -0.5) & (rim > radius - 1.5)
        near = d < d.min() + 6 if len(d) else d
        step = np.floor(angle * radius / 2.2 + near * 1.0)
        out[on_tread & (step % 2 == 0)] = -0.7
        out[on_tread & (np.abs(d - d.min() - 6) < 0.6)] = 0
        out[(n[2] < -0.5) & (np.abs(rim - radius + 1.6) < 0.8)] = -1.6
        out[(n[2] < -0.5) & (np.abs(rim - radius + 5.5) < 0.6)] = -0.8
        colors = [None] * len(x)
        for a, reach, inner in bare:
            wave = reach * (1 + 0.35 * np.sin(d * 1.7 + a * 9) + 0.25 * np.sin(rim * 2.1))
            hit = (np.abs(angle - a) * radius < wave) & (rim > inner)
            for i in np.where(hit)[0]:
                colors[i] = RUBBER[3 if n[1][i] > 0.5 else 2]
        return out, colors
    return mark


def tyres():
    """Четыре покрышки, вкопанные наполовину: ограда площадки. Разный размер, глубина, краска, местами она облезла."""
    width, ground = 6 * CELL, 50
    s = Scene(width, 58, ground)
    under = Image.new("RGBA", (width, 58))
    shade = under.load()
    for cx, sink, radius, paint, shift, bare in ((25, 2, 20.5, "blue", 1, ((2.3, 3.5, 13), (0.4, 2.5, 16))), (71, -1, 20.5, "yellow", 0, ()), (118, 7, 19, "white", 0, ((1.1, 4, 15),)), (165, 1, 22, "red", 0, ((2.75, 3, 12), (1.5, 2.5, 18)))):
        s.add(minus(rod_d(cx, -sink, radius, shift, shift + 12), rod_d(cx, -sink, radius - 9.5, -5, 40)), PAINTS[paint], 0, tread(cx, -sink, radius, bare))
        # В проёме тень скошена ступенями
        hole = radius - 9.5
        for y in range(int(hole - sink) + 1):
            half = math.sqrt(max(0, hole ** 2 - (y + sink) ** 2))
            for x in range(int(cx - half), int(cx + half - 3 - y * 0.9)):
                shade[x, ground - shift - y] = (0, 0, 0, 90)
        for x in range(int(cx - radius + 4), int(cx + radius + 4)):
            for y in range(ground - 1, ground + 2 + (x // 5) % 2):
                shade[x, y] = (0, 0, 0, 65)
    under.alpha_composite(s.render(back=40, skirt=0))
    px, rnd = under.load(), random.Random(4)
    for x, dy in ((3, 0), (38, 1), (52, 1), (83, 0), (100, 2), (131, 1), (143, 1), (180, 0), (98, 0), (108, 1), (124, 1), (136, 0)):
        tuft(px, x, ground + dy, rnd)
    return under


FLAT = 0.575      # круг в плане рисуется эллипсом 2:1


def tyre_bed():
    """Лежачая покрышка с землёй и цветами: виден бок с канавками, верхняя боковина, тёмный внутренний борт."""
    width, height, ground = 2 * CELL, 60, 52
    s = Scene(width, height, ground)
    cx, cd, radius, tall = 32, 13.5, 22.5, 13

    def spread(x, d):
        return np.hypot(x - cx, (d - cd) / FLAT)

    def ring(x, h, d):
        r = spread(x, d)
        bulge = radius - 0.05 * (h - tall / 2) ** 2
        return np.maximum(np.maximum(r - bulge, 13.5 - r), np.maximum(-h, h - tall)) * FLAT

    def grooves(x, h, d, n):
        out = np.zeros(x.shape)
        r, angle = spread(x, d), np.arctan2((d - cd) / FLAT, x - cx)
        side = n[1] < 0.6
        row = (h > tall / 2).astype(int)
        out[side & (np.floor(angle * radius / 2.4 + row) % 2 == 0) & (h > 1.5) & (h < tall - 2.5)] = -0.8
        out[side & (np.abs(h - tall / 2) < 0.6)] = -0.4
        out[~side & (np.abs(r - 19) < 0.6)] = -1
        out[~side & (r < 15)] = -2.4
        colors = [None] * len(x)
        for a, reach, low, high in ((-1.95, 4, 0, 6), (-0.7, 3, 7, 14), (2.6, 3.5, 12, 14)):
            hit = (np.abs(angle - a) * radius < reach * (1 + 0.4 * np.sin(h * 1.9 + a))) & (h >= low) & (h <= high) & (r > 16)
            for i in np.where(hit)[0]:
                colors[i] = RUBBER[3 if n[1][i] > 0.5 else 2]
        return out, colors
    s.add(ring, PAINTS["white"], 0, grooves)
    s.add(lambda x, h, d: np.maximum(spread(x, d) - 13.6, np.maximum(-h, h - 12.2)) * FLAT, SOIL + (SOIL[4],), -2, seam=False)
    im = s.render(back=60, skirt=9)
    rnd = random.Random(8)
    low = ground - round(12 + 0.87 * cd)
    grow(im, 28, low + 3, 17, 21, LEAFY, 5, SMALL, GOLD, rnd)
    grow(im, 38, low + 4, 9, 10, LEAFY, 1, SMALL, ORANGE, rnd)
    # Два листа свисают через борт
    hang = Tree(width, height, 3, LEAFY, LEAFY)
    for x, y, tone in ((21, low + 4, 2), (20, low + 8, 3)):
        hang.stamp(x, y, tone)
    im.alpha_composite(hang.render())
    return im


# ---------- Доски и пень ----------

PLANK = "3b2b29", "483633", "5a443f", "69514a", "7a675b", "8d7b6d"
PALE = "3f352e", "57493f", "6b5b4e", "7f6e5f", "928171", "a39382"


def boards():
    """Куча досок после ремонта: лежат на земле внахлёст, концы вразнобой, верхняя наискось."""
    width, ground = 4 * CELL, 48
    s = Scene(width, 58, ground)

    def plank(x0, x1, h0, d0, wide, skew, tones, tone, nails):
        def f(x, h, d):
            shifted = d - skew * (x - x0)
            return np.maximum(np.maximum(np.maximum(x0 - x, x - x1), np.maximum(h0 - h, h - h0 - 3)), np.maximum(d0 - shifted, shifted - d0 - wide))

        def mark(x, h, d, n):
            out, across = np.zeros(x.shape), d - skew * (x - x0) - d0
            top = n[1] > 0.7
            for a, size, at in ((x0 + (x1 - x0) * 0.22, 19, 0.62), (x0 + (x1 - x0) * 0.6, 13, 0.3)):
                out[top & (np.abs(across - wide * at) < 0.6) & (x > a) & (x < a + size)] = -1
            for a in nails:
                out[top & (np.abs(x - a) < 1) & (np.abs(across - wide / 2) < 1.1)] = -3
            return out
        s.add(f, tones, tone, mark)
    plank(6, 112, 0, 0, 10, 0, PLANK, 0, (11, 107))
    plank(14, 120, 0, 10.5, 11, 0, PALE, -0.2, (19,))
    plank(3, 104, 0, 22, 10, 0, PLANK, 0.2, (8, 99))
    plank(18, 124, 0, 32.5, 9, 0, PLANK, -0.3, (119,))
    plank(10, 116, 3, 3, 11, 0.14, PALE, 0.2, (15, 111))
    im = s.render(back=70, skirt=10)
    px, rnd = im.load(), random.Random(9)
    for x, y in ((2, ground + 1), (112, ground), (120, ground - 9)):
        tuft(px, x, y, rnd)
    return im


def stump():
    """Пень спиленной берёзы: светлый спил с кольцами, белая кора в чёрных пятнах, у корней трава."""
    width, height, ground = CELL + 8, 46, 38
    cx, cd, r, tall = 20, 9, 12.5, 17
    bark = "3a3230", "4a423e", "837a72", "a89f94", "bfb6aa", "cdc5b8"
    wood = "4a3520", "7a5c39", "94724a", "ab895c", "bf9d6e", "cbac7f"
    s = Scene(width, height, ground)

    def spread(x, d):
        return np.hypot(x - cx, (d - cd) / FLAT)

    def patches(x, h, d, n):
        out = np.zeros(x.shape)
        # Широкое пятно, две узкие чечевички, корка у земли
        for a, b, wide, high in ((24, 10, 11, 2.6), (13, 13, 5, 1), (11, 5.5, 4, 1), (29, 3, 7, 1.6), (17, 7, 3, 1)):
            out[(np.abs(x - a) < (wide / 2) * (1 - (np.abs(h - b) / high) ** 1.5 * 0.6)) & (np.abs(h - b) < high) & (n[1] < 0.5)] = -3
        return out

    def rings(x, h, d, n):
        out = np.zeros(x.shape)
        far = np.hypot(x - cx + 1.5, (d - cd) / FLAT - 1)
        out[(np.abs(far - 8) < 0.6) | (np.abs(far - 4.2) < 0.6)] = -1
        # Трещина от сердцевины к краю
        out[(np.abs((d - cd) / FLAT - (x - cx) * 0.4) < 0.9) & (x > cx - 1) & (x < cx + 10)] = -2.4
        return out

    def flare(x, h, d):
        # Книзу комель расходится
        return np.maximum(spread(x, d) - r - np.clip(1 - h / 8, 0, 1) ** 2 * 4, np.maximum(-h, h - tall)) * FLAT
    s.add(flare, bark, 0, patches)
    s.add(lambda x, h, d: np.maximum(spread(x, d) - r + 1.6, np.maximum(tall - 1 - h, h - tall - 0.5)) * FLAT, wood, 0, rings, seam=False)
    im = s.render(back=40, skirt=9)
    px, rnd = im.load(), random.Random(2)
    for x, y in ((3, ground - 1), (28, ground), (12, ground + 2)):
        tuft(px, x, y, rnd)
    return im


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    images = {f"flower_strip_{i + 4 * ends}": flower_strip(i, ends) for ends in range(4) for i in range(4)}
    images |= {"tyres": tyres(), "tyre_bed": tyre_bed(), "boards": boards(), "stump": stump()}
    for name, im in images.items():
        im.save(os.path.join(out, name + ".png"))

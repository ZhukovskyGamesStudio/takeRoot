"""Деревья двора: берёзы и молодое деревце. Запуск из корня: python Tools/ArtGeneration/trees.py [папка]

Крона складывается из ярусов: нижние позади, верхние нависают и бросают на них тень. Край каждого пятна света
состоит из листьев, как у дерева художника (Assets/Sprites/Furniture/tree.png), оттуда же число тонов."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import greens
import guard  # не даёт писать поверх нарисованного

OUT = "Assets/Sprites/Generated/Yard"
BIRCH = "3f4a26", "4f5f31", "5d6f3a", "6d8147", "7d9156"
BIG = "37451f", "47592b", "536834", "617a40", "6f8a4c"
YOUNG = "3a4722", "48592c", "566a35", "657e42", "748e50"
BARK = "3a3230", "6f6862", "979087", "bcb5a9", "d2cbbe"
WOOD = "32261e", "43352b", "4b3c31", "554639", "604f3f"
SHADOW = (0, 0, 0, 65)
# Лист остриём вниз; остальные — он же с наклоном
LEAVES = [[(1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (1, 4), (2, 4), (1, 5)],
          [(0, 0), (1, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (3, 3), (2, 4), (3, 4), (3, 5)],
          [(2, 0), (3, 0), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (0, 3), (1, 3), (2, 3), (0, 4), (1, 4), (0, 5)]]


def big_leaf(rows):
    return [(x + (5 - len(row)) // 2, y) for y, row in enumerate(rows) for x, c in enumerate(row) if c == "#"]


# В натуральную величину листа художника: семь-восемь пикселей в длину
BIG_LEAVES = [big_leaf(rows) for rows in (("  ##  ", " #### ", "######", "######", " #### ", " #### ", "  ##  ", "  #   "),
                                          (" ##   ", "####  ", "##### ", "######", " #####", "  ####", "   ## ", "    # "),
                                          ("   ## ", "  ####", " #####", "######", "##### ", "####  ", " ##   ", " #    "))]


def color(c, a=255):
    return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


class Tree:
    def __init__(self, width, height, seed, tones, bark, side=5):
        self.w, self.h, self.rnd, self.tones, self.bark, self.side = width, height, random.Random(seed), tones, bark, side
        # Листья художника. С ними крона рисуется округлыми шапками
        self.drawn = None
        self.leaf = np.zeros((height, width), int)      # 0 — листвы нет, 1..4 — тон
        self.wood = np.zeros((height, width), int)
        self.shadow = np.zeros((height, width), bool)
        self.thin = np.zeros((height, width), bool)     # висячие ветки: у них нет обводки

    def ground(self, cx, cy, rx):
        """Тень кроны на земле: эллипс 2:1 с травяным краем."""
        up = down = 0
        for x in range(self.w):
            k = 1 - ((x + 0.5 - cx) / rx) ** 2
            if k > 0:
                half = rx / 2 * math.sqrt(k)
                # Травинки: край держится по две-три колонки и прыгает
                if x % 3 == 0 or self.rnd.random() < 0.3:
                    up, down = self.rnd.randint(0, 4), self.rnd.randint(0, 5)
                self.shadow[max(0, int(cy - half) + up):min(self.h, int(cy + half) - down), x] = True

    def trunk(self, points, flare=1.0):
        """points — (x, y, ширина) сверху вниз."""
        for (x0, y0, w0), (x1, y1, w1) in zip(points, points[1:]):
            for y in range(int(y0), int(y1)):
                k = (y - y0) / (y1 - y0)
                cx, half = x0 + (x1 - x0) * k, (w0 + (w1 - w0) * k) / 2
                for x in range(int(round(cx - half)), int(round(cx + half))):
                    if 0 <= x < self.w and 0 <= y < self.h:
                        u = (x + 0.5 - cx) / half
                        self.wood[y, x] = 1 if u > 0.72 or half < 1.6 else 2 if u > 0.3 or u < -0.86 else 3 if u > -0.05 or u < -0.6 else 4

    def foot(self, cx, base, wide):
        """Низ ствола круглый и врастает в землю корнями: край неровный."""
        for x in range(int(cx - wide / 2), int(cx + wide / 2)):
            u = (x + 0.5 - cx) / (wide / 2)
            deep = round(wide * 0.17 * math.sqrt(1 - min(1, u * u)) + (1 if int(x - cx) // 4 % 2 else 0))
            for y in range(int(base), int(base) + deep):
                self.wood[y, x] = 2 if u > 0.2 or y > base + deep - 3 else 3

    def leafed(self, accents):
        """Крона целиком из листьев: у каждого листа один тон, светлые лежат поверх тёмных. Полос и бахромы не бывает."""
        self.close_cracks()
        plain, spots = self.leaf.copy(), []
        for y in range(1, self.h, 5):
            for x in range(1 + y // 5 % 2 * 3, self.w, 6):
                xx, yy = min(self.w - 1, max(0, x + self.rnd.randint(-2, 2))), min(self.h - 1, max(0, y + self.rnd.randint(-2, 2)))
                if plain[yy, xx]:
                    tone = plain[yy, xx]
                    # Отвесная граница двух масс выглядит швом: листья заходят через неё в обе стороны
                    left, right = plain[yy, max(0, xx - 9)], plain[yy, min(self.w - 1, xx + 9)]
                    if left and right and left != right and plain[max(0, yy - 7), xx] == tone == plain[min(self.h - 1, yy + 7), xx]:
                        tone = left if yy // 11 % 2 else right
                    spots.append((tone, yy, xx))
        self.rnd.shuffle(spots)
        for tone, y, x in sorted(spots, key=lambda s: s[0]):
            self.stamp(x, y, tone, None, self.rnd.choice(self.drawn or BIG_LEAVES))
        # Край кроны тоже из листьев: они торчат наружу
        solid = np.pad(plain > 0, 1)
        out_x = (solid[1:-1, :-2].astype(int) - solid[1:-1, 2:])
        out_y = (solid[:-2, 1:-1].astype(int) - solid[2:, 1:-1])
        ys, xs = np.where((plain > 0) & ((out_x != 0) | (out_y != 0)))
        taken = np.zeros(plain.shape, bool)
        for i in self.rnd.sample(range(len(ys)), len(ys)):
            y, x = int(ys[i]), int(xs[i])
            gap = self.rnd.choice((3, 4, 6))
            if not taken[max(0, y - gap):y + gap, max(0, x - gap):x + gap].any():
                taken[y, x] = True
                self.stamp(x + int(out_x[y, x]) * self.rnd.randint(0, 2), y + int(out_y[y, x]), plain[y, x], None, self.rnd.choice(self.drawn or BIG_LEAVES))
        # По два-три листа выбиваются из света в тень чуть ниже границы
        inside = plain > 0
        borders = [(tone, y, x) for tone, y, x in spots if y > 16 and plain[y - 14, x] == tone + 1 and plain[y - 5, x] == tone]
        for tone, y, x in self.rnd.sample(borders, min(accents, len(borders))):
            for k in range(self.rnd.randint(1, 3)):
                self.stamp(x + 7 * k, y + (0, 3, -2)[k], tone + 1, inside, self.rnd.choice(self.drawn or BIG_LEAVES))
        if self.drawn:
            # Тёмный низ не пустой: редкие группы листьев
            for y in range(12, self.h, 17):
                for x in range(8, self.w, 26):
                    xx, yy = x + self.rnd.randint(-9, 9), y + self.rnd.randint(-6, 6)
                    if 0 <= xx < self.w and yy < self.h and plain[yy, xx] == 1 and self.rnd.random() < 0.8:
                        for k in range(self.rnd.randint(2, 4)):
                            self.stamp(xx + (0, 7, -6, 2)[k], yy + (0, 3, 4, 8)[k], 2, plain == 1, self.rnd.choice(self.drawn))
        self.remove_crumbs()

    def fill_gaps(self):
        """Одинокий просвет посреди кроны читается дырой."""
        outside, queue = np.zeros((self.h, self.w), bool), [(y, x) for x in range(self.w) for y in (0, self.h - 1)] + [(y, x) for y in range(self.h) for x in (0, self.w - 1)]
        while queue:
            y, x = queue.pop()
            if 0 <= y < self.h and 0 <= x < self.w and not outside[y, x] and not self.leaf[y, x]:
                outside[y, x] = True
                queue += [(y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)]
        self.leaf[~outside & (self.leaf == 0)] = 1

    def mark(self, x, y, length, height=1):
        for j in range(height):
            for i in range(length - j):
                if 0 <= y + j < self.h and 0 <= x + i < self.w and self.wood[y + j, x + i]:
                    self.wood[y + j, x + i] = -1

    def stamp(self, x, y, tone, only=None, shape=None):
        for a, b in shape or self.rnd.choice(LEAVES):
            xx, yy = x + a - 2, y + b - 2
            if 0 <= xx < self.w and 0 <= yy < self.h and (only is None or only[yy, xx]):
                self.leaf[yy, xx] = tone

    def close_cracks(self):
        """Узкая щель между ярусами читается трещиной."""
        gap = 11
        for x in range(self.w):
            rows = np.where(self.leaf[:, x] > 0)[0]
            for a, b in zip(rows, rows[1:]):
                if 1 < b - a <= gap:
                    self.leaf[a + 1:b, x] = 1

    def remove_crumbs(self):
        """Одиночные пиксели тона, оставшиеся от перекрытых листьев."""
        for _ in range(2):
            old = np.pad(self.leaf, 1)
            for y, x in zip(*np.where(self.leaf > 0)):
                around = [old[y + a, x + b] for a in range(3) for b in range(3) if (a, b) != (1, 1)]
                if around.count(old[y + 1, x + 1]) <= 1:
                    self.leaf[y, x] = max(set(around), key=around.count) or old[y + 1, x + 1]

    def strand(self, x, y, length):
        """Плакучая ветка: сплошная прядь, книзу тоньше, на ней листья."""
        for k in range(length):
            wide = 5 if k < 5 else 4 if k < 9 else 3 if k < length * 0.6 else 2 if k < length - 3 else 1
            shift = round(math.sin((k + x) / 5) * 0.8)
            for i in range(wide):
                yy, xx = y + k, x + i + shift
                if 0 <= yy < self.h and 0 <= xx < self.w and not self.leaf[yy, xx]:
                    self.leaf[yy, xx], self.thin[yy, xx] = 1, True
            if k % 6 == 3 and k < length - 4:
                side = x + shift + (wide if k // 6 % 2 else -1)
                for j in range(3):
                    if 0 <= y + k + j < self.h and 0 <= side < self.w and not self.leaf[y + k + j, side]:
                        self.leaf[y + k + j, side], self.thin[y + k + j, side] = 1, True

    def fringe(self, x, count, spread, longest):
        """Группа прядей по нижнему краю кроны."""
        for i in range(count):
            xx = int(x + (i - (count - 1) / 2) * spread + self.rnd.randint(-2, 2))
            column = np.where(self.leaf[:, min(self.w - 1, max(0, xx))] > 0)[0]
            # Перед стволом пряди не висят: на белом они читались бы трещинами
            if len(column) and not self.wood[min(self.h - 1, int(column[-1]) + 6), max(0, xx - 4):xx + 6].any():
                self.strand(xx, int(column[-1]) - 3, self.rnd.randint(longest // 3, longest))

    def clump(self, cx, cy, rx, ry, bright=0.0, top=4):
        """Ярус кроны: светлый верх, тёмный низ. Под ним тень на том, что ниже."""
        yy, xx = np.mgrid[0:self.h, 0:self.w] + 0.5
        phase, wave = self.rnd.uniform(0, 6), self.rnd.uniform(0.05, 0.09)
        angle = np.arctan2(yy - cy, xx - cx)
        bump = 1 + wave * np.sin(angle * 5 + phase) + wave * 0.6 * np.sin(angle * 9 + phase * 2)
        u, v = (xx - cx) / rx / bump, (yy - cy) / ry / bump
        body = u * u + v * v < 1
        under = (u * u + (v - 0.36) ** 2 < 1.0) & ~body & (self.leaf > 1)
        self.leaf[under] -= 1
        if self.drawn:
            # Округлая шапка: свет падает сверху, границы тонов дугами вниз
            depth = np.sqrt(u * u * 0.75 + (v + 0.75) ** 2) + 0.05 * np.sin(angle * 7 + phase) - bright
            level = np.where(depth < 0.62, 4, np.where(depth < 1.0, 3, np.where(depth < 1.4, 2, 1)))
            self.leaf[body] = np.minimum(level, top)[body]
            return
        slope = v + self.rnd.choice((0.28, 0.2, -0.12)) * u + 0.05 * np.sin(xx / 7 + phase) - bright
        level = np.where(slope < -0.4, 4, np.where(slope < 0.05, 3, np.where(slope < 0.5, 2, 1)))
        level = np.where(u * u + v * v > 0.9, np.minimum(level, 3), level)
        self.leaf[body] = np.minimum(level, top)[body]

    def render(self):
        self.fill_gaps()
        out = Image.new("RGBA", (self.w, self.h))
        px = out.load()
        solid = (self.leaf > 0) | (self.wood != 0)

        def get(a, y, x):
            return a[y, x] if 0 <= y < self.h and 0 <= x < self.w else 0
        for y in range(self.h):
            for x in range(self.w):
                near = [(y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)]
                if self.leaf[y, x]:
                    edge = any(not get(solid, *n) for n in near)
                    px[x, y] = color(self.tones[1 if self.thin[y, x] else 0 if edge else self.leaf[y, x]])
                elif self.wood[y, x]:
                    edge = any(not get(solid, *n) for n in near[2:]) or not get(solid, *near[0])
                    # Под самой кроной ствол в тени
                    ragged = x // 2 * 7 % 5
                    shaded = sum(any(get(self.leaf, y - k, x) for k in range(1, reach + ragged)) for reach in (9, 20))
                    t = self.wood[y, x]
                    px[x, y] = color(self.bark[0 if t < 0 else 1 if edge and self.bark is BARK else 0 if edge else max(1, t - shaded)])
                elif self.shadow[y, x]:
                    px[x, y] = SHADOW
        return out


def birch(seed, width, height, lean, masses, bark, fork=None, leaves=()):
    """masses — (x, y, полуширина, полувысота, свет, самый светлый тон) в долях кроны, от нижних к верхним."""
    t = Tree(width, height, seed, BIRCH, BARK, 8)
    rnd = t.rnd
    cx, base, top, crown = width / 2, height - 42, 8, int(height * 0.69)
    t.ground(cx + 4, base - 2, width * 0.33)
    if fork:
        t.trunk([(cx + fork, top + 170, 4), (cx + fork * 0.7, crown - 10, 10), (cx + 8, base - 50, 13), (cx + 5, base - 4, 16)])
    t.trunk([(cx + lean, top + 50, 4), (cx + lean * 0.7, crown - 130, 9), (cx + lean * 0.4, crown - 10, 13), (cx - lean * 0.25, base - 90, 15), (cx, base - 30, 17), (cx, base - 11, 20), (cx, base - 4, 24), (cx, base, 30)])
    t.foot(cx, base, 30)
    # Чёрные чечевички поперёк ствола
    y = top + 80
    while y < base - 40:
        n = rnd.choice((3, 4, 6, 8))
        row = np.where(t.wood[y] != 0)[0]
        if len(row):
            t.mark(int(rnd.choice((row[0] + 1, row[0] + 3, max(row[0] + 1, row[-1] - n)))), y, n, 1 if n < 6 else 2)
        y += rnd.choice((7, 11, 14, 19, 24))
    # У земли корка: рваные пятна, у каждой берёзы свои
    for x, up, rows in bark:
        for j, n in enumerate(rows):
            t.mark(int(cx + x) + (j * 5 + n) % 3, base - up + j, n)
    for x, y, rx, ry, bright, brightest in masses:
        t.clump(cx + lean * (1 - y) + x * width / 2, top + y * (crown - top), rx * width / 2, ry * (crown - top), bright, brightest)
    t.leafed(40)
    # Группы листьев на тёмном месте
    for x, y in leaves:
        for i in range(rnd.randint(2, 3)):
            t.stamp(x + i * 4, y + (0, 2, -1)[i], 2)
    for x, count, spread, longest in ((-0.62, 3, 7, 26), (-0.2, 2, 8, 18), (0.12, 3, 7, 34), (0.55, 4, 7, 40)):
        t.fringe(cx + x * width / 2, count, spread, longest)
    return t.render()


BIRCHES = [
    dict(seed=3, width=236, height=604, lean=8,
         masses=((-0.40, 0.90, 0.40, 0.085, -0.25, 3), (0.06, 0.93, 0.36, 0.07, -0.4, 2), (0.42, 0.86, 0.44, 0.095, -0.3, 3), (-0.58, 0.74, 0.36, 0.09, -0.05, 3), (0.60, 0.70, 0.34, 0.09, -0.15, 3),
                 (-0.20, 0.64, 0.44, 0.105, -0.25, 3), (0.34, 0.58, 0.46, 0.11, -0.25, 3), (-0.52, 0.52, 0.40, 0.105, 0.0, 4), (0.04, 0.46, 0.40, 0.10, -0.3, 2), (0.50, 0.42, 0.38, 0.10, -0.1, 3),
                 (-0.32, 0.33, 0.42, 0.11, 0.05, 4), (0.24, 0.27, 0.40, 0.10, -0.1, 3), (-0.12, 0.17, 0.36, 0.09, 0.0, 3), (0.10, 0.09, 0.32, 0.085, 0.15, 4)),
         leaves=((78, 304), (84, 326), (126, 302), (132, 318), (146, 309), (147, 326), (72, 314)),
         bark=((-8, 36, (4, 6, 5, 3)), (1, 26, (3, 7, 6, 2)), (-11, 16, (5, 9, 9, 7, 8, 4)), (2, 9, (4, 9, 10, 11, 8, 5)), (-13, 3, (6, 9, 7)))),
    dict(seed=11, width=220, height=540, lean=-10, fork=26,
         masses=((-0.52, 0.82, 0.38, 0.10, -0.2, 3), (-0.06, 0.915, 0.44, 0.085, -0.42, 3), (0.46, 0.84, 0.42, 0.105, -0.25, 3), (-0.60, 0.64, 0.34, 0.10, 0.0, 4), (0.58, 0.62, 0.36, 0.11, -0.1, 3),
                 (0.08, 0.64, 0.44, 0.115, -0.3, 3), (-0.30, 0.48, 0.44, 0.115, -0.05, 3), (0.40, 0.42, 0.44, 0.12, -0.05, 4), (-0.40, 0.30, 0.36, 0.10, 0.05, 4), (0.08, 0.24, 0.42, 0.11, -0.1, 3), (0.0, 0.11, 0.34, 0.10, 0.12, 4)),
         bark=((-6, 30, (7, 9, 4)), (0, 18, (3, 5, 8, 8, 6, 3)), (-12, 8, (8, 12, 11, 7, 3)), (6, 4, (5, 6, 4)))),
    dict(seed=24, width=196, height=460, lean=6,
         masses=((-0.30, 0.90, 0.44, 0.095, -0.25, 3), (0.34, 0.88, 0.44, 0.10, -0.3, 3), (-0.56, 0.72, 0.38, 0.11, 0.0, 4), (0.56, 0.68, 0.38, 0.115, -0.1, 3), (0.0, 0.62, 0.46, 0.12, -0.3, 2),
                 (-0.36, 0.48, 0.44, 0.125, 0.0, 4), (0.38, 0.43, 0.42, 0.12, -0.1, 3), (-0.06, 0.29, 0.46, 0.125, -0.05, 3), (0.08, 0.12, 0.36, 0.11, 0.15, 4)),
         bark=((-2, 44, (5, 8, 3)), (-9, 24, (4, 5, 7, 5)), (3, 14, (6, 8, 9, 9, 5, 4)), (-13, 6, (6, 10, 9, 5)))),
]


def young(seed):
    """Молодая рябина у дома: тонкий ствол, негустая крона."""
    width, height = 144, 296
    t = Tree(width, height, seed, YOUNG, WOOD)
    cx, base = width / 2, height - 26
    t.ground(cx + 2, base - 1, 44)
    t.trunk([(cx + 4, 60, 3), (cx + 3, 150, 7), (cx, base - 24, 9), (cx, base - 5, 11), (cx, base, 15)])
    t.foot(cx, base, 15)
    # Ветки расходятся на разной высоте, загибаются вверх и к концу тоньше
    for y, side, reach in ((196, -1, 36), (178, 1, 32)):
        for i in range(reach):
            for k in range(4 if i < 10 else 3 if i < 20 else 2):
                t.wood[int(y - i * 0.55 - i * i * 0.016 + k), int(cx + 2 + side * i)] = 1
    for x, y, rx, ry, bright, brightest in ((2, 132, 40, 28, -0.3, 2), (-30, 140, 34, 31, -0.15, 3), (32, 132, 34, 33, -0.2, 3), (-14, 100, 44, 36, 0.0, 3), (24, 80, 38, 36, 0.0, 4), (-6, 48, 36, 36, 0.1, 4)):
        t.clump(cx + x, y, rx, ry, bright, brightest)
    t.leafed(14)
    return t.render()


def big(seed, width, height, masses, accents=70, trunk=0, crown=0, leaves=None, fork=False, seams=()):
    """Дерево двора, силуэт не такой, как у художника. masses в пикселях от нижних к верхним. Без trunk ствол потом ставит on_drawn_trunk."""
    t = Tree(width, height, seed, BIG, WOOD)
    t.drawn = leaves
    cx, base = width / 2, height - 40
    if trunk:
        t.ground(cx + 2, base + 1, trunk * 2.7)
        if fork:
            t.trunk([(cx - 40, crown - 24, trunk * 0.35), (cx - 26, crown, trunk * 0.5), (cx - 7, base - 24, trunk * 0.6), (cx - 2, base - 12, trunk * 0.7)])
        t.trunk([(cx + 34, crown - 26, trunk * 0.4), (cx + 21, crown, trunk * 0.55), (cx + 6, base - 24, trunk * 0.65), (cx, base - 9, trunk), (cx, base, trunk * 1.3)] if fork else
                [(cx + 5, crown - 30, trunk * 0.5), (cx + 3, crown, trunk * 0.7), (cx - 1, base - 26, trunk * 0.8), (cx, base - 9, trunk), (cx, base, trunk * 1.3)])
        t.foot(cx, base, trunk * 1.3)
        for y, side in () if fork else ((crown + 18, -1), (crown + 10, 1)):
            for i in range(34):
                for k in range(max(3, 7 - i // 6)):
                    t.wood[int(y - i * 0.7 - i * i * 0.008 + k), int(cx + side * (trunk * 0.3 + i))] = 1 if k > 3 else 2
    for x, y, rx, ry, bright, brightest in masses:
        t.clump(cx + x, y, rx, ry, bright, brightest)
    t.leafed(accents)
    # Край светлой шапки не прямой: листья с обеих сторон заходят друг за друга
    for x, high, low in seams:
        for i, y in enumerate(range(high, low + 1, 5)):
            across = -((y - high) / (low - high)) ** 2 * 9
            side = 1 if i % 2 else -1
            near = int(min(max(x + across + side * 9, 0), width - 1))
            tone = t.leaf[y, near]
            if tone > 0:
                for k in range(2):
                    t.stamp(int(x + across - side * t.rnd.randint(0, 5)) + k * side * 4, y + k * 2, tone, t.leaf > 0)
    return t.render()


def drawn_leaves(tree):
    """Формы отдельных листьев с дерева художника: светлые островки на более тёмном."""
    px, found, seen = tree.load(), [], set()
    shades = [greens.rgb(c) for c in ("6f8a4c", "617a40", "536834", "47592b", "43542a", "3e4f26", "37451f")]
    for y in range(60, 290):
        for x in range(10, tree.width - 10):
            tone = px[x, y][:3]
            if (x, y) in seen or tone not in shades[:3]:
                continue
            part, queue, around = [], [(x, y)], []
            seen.add((x, y))
            while queue:
                a, b = queue.pop()
                part.append((a, b))
                for q in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                    if px[q][:3] == tone and q not in seen:
                        seen.add(q)
                        queue.append(q)
                    elif px[q][:3] != tone:
                        around.append(px[q][:3])
            wide, high = max(a for a, _ in part) - min(a for a, _ in part) + 1, max(b for _, b in part) - min(b for _, b in part) + 1
            darker = sum(c in shades and shades.index(c) > shades.index(tone) for c in around)
            if 16 <= len(part) <= 60 and wide <= 12 and 5 <= high <= 12 and darker > 0.9 * len(around):
                left, top = min(a for a, _ in part) + wide // 2 - 2, min(b for _, b in part) + high // 2 - 2
                found.append([(a - left, b - top) for a, b in part])
    return found


# В копии дерева художника: где кончается крона и где середина ствола
DRAWN_CROWN, DRAWN_TRUNK = 300, 174


def on_drawn_trunk(im, tree, crown, flipped):
    """Крона im встаёт на ствол с корнями и тенью из копии дерева художника, crown — низ кроны."""
    wood = {greens.rgb(c) for c in list(greens.CHALK) + list(greens.CHALK.values())}
    under = Image.new("RGBA", tree.size)
    for y in range(DRAWN_CROWN - 8, tree.height):
        for x in range(tree.width):
            p = tree.getpixel((x, y))
            if 0 < p[3] < 255 or p[3] and (y > 325 or p[:3] in wood):
                under.putpixel((x, y), p)
    # Щели у развилки художник закрасил тёмным, а не оставил сквозными
    for y in range(DRAWN_CROWN - 8, 340):
        row = [x for x in range(under.width) if under.getpixel((x, y))[3] == 255]
        for a, b in zip(row, row[1:]):
            if 1 < b - a <= 6:
                for x in range(a + 1, b):
                    under.putpixel((x, y), greens.rgb("32261e") + (255,))
    middle = DRAWN_TRUNK
    if flipped:
        under, middle = under.transpose(Image.Transpose.FLIP_LEFT_RIGHT), tree.width - 1 - DRAWN_TRUNK
    out = Image.new("RGBA", (im.width, crown + tree.height - DRAWN_CROWN))
    out.paste(under, (im.width // 2 - middle, crown - DRAWN_CROWN))
    # Под кроной ствол в тени
    out.alpha_composite(im.crop((0, 0, im.width, min(im.height, out.height))))
    return out


# Низкая широкая липа из отдельных шапок и высокий клён, у которого крона уже: рисунок кроны, её низ и отражён ли ствол
CROWNS = [
    (dict(seed=7, width=384, height=300, accents=40,
          masses=((-95, 214, 62, 44, -0.1, 3), (92, 218, 64, 42, -0.15, 3), (-2, 226, 66, 42, -0.1, 3), (-116, 148, 56, 52, 0.0, 3), (118, 152, 56, 50, -0.05, 3), (44, 160, 58, 50, 0.0, 3), (-42, 154, 60, 52, 0.05, 3),
                  (-68, 86, 66, 58, 0.1, 4), (70, 92, 64, 56, 0.05, 4), (4, 64, 66, 52, 0.15, 4))), 250, True),
    (dict(seed=19, width=276, height=350, accents=40,
          masses=((2, 292, 56, 40, -0.15, 3), (52, 284, 58, 40, -0.15, 3), (-48, 280, 60, 42, -0.1, 3), (-78, 218, 50, 50, 0.0, 3), (80, 222, 50, 50, -0.05, 3), (2, 220, 60, 50, 0.0, 3), (52, 154, 60, 54, 0.0, 3), (-54, 148, 60, 54, 0.05, 4),
                  (44, 92, 54, 50, 0.05, 4), (-14, 68, 64, 56, 0.15, 4))), 312, False),
]
# Яблоня на участке: низкая, крона начинается над головой
APPLES = [dict(seams=((60, 30, 74),), seed=31, width=214, height=226, crown=132, trunk=22, accents=30,
             masses=((-52, 112, 44, 32, -0.2, 3), (50, 116, 46, 30, -0.25, 3), (0, 122, 44, 28, -0.4, 2), (-44, 66, 48, 40, 0.05, 4), (46, 70, 48, 40, -0.1, 3), (4, 46, 52, 36, 0.1, 4))),
          # Ниже и шире
          dict(seams=((91, 26, 52),), seed=44, width=250, height=216, crown=108, trunk=24, accents=30,
               masses=((-74, 98, 40, 28, -0.2, 3), (66, 102, 46, 28, -0.25, 3), (-6, 106, 50, 26, -0.4, 2), (-60, 62, 50, 34, 0.0, 4), (70, 66, 42, 32, -0.1, 3), (8, 58, 48, 34, 0.0, 3), (28, 40, 44, 30, 0.1, 4))),
          # Ствол раздваивается у земли, крона из двух половин
          dict(seams=((61, 42, 90),), seed=52, width=226, height=250, crown=142, trunk=22, accents=30, fork=True,
               masses=((-48, 126, 46, 30, -0.2, 3), (48, 118, 50, 32, -0.2, 3), (62, 80, 40, 34, -0.05, 3), (-54, 84, 46, 40, 0.0, 4), (30, 56, 46, 42, 0.1, 4), (-22, 70, 34, 28, -0.1, 3)))]


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    images = {f"birch_{i}": birch(**options) for i, options in enumerate(BIRCHES)} | {"tree_young": young(5)}
    for name, im in images.items():
        im.save(os.path.join(out, name + ".png"))
    # Стволы парами: простой и побелённый. Деревья художника перекрашивает greens.py
    drawn = [Image.open(os.path.join(out, f"tree_big_{i}.png")).convert("RGBA") for i in range(2)]
    for i, (options, crown, flipped) in enumerate(CROWNS):
        im = big(leaves=drawn_leaves(drawn[0]), **options)
        for white in range(2):
            on_drawn_trunk(im, drawn[white], crown, flipped).save(os.path.join(out, f"tree_big_{2 + 2 * i + white}.png"))
    for i, options in enumerate(APPLES):
        apple = big(**options)
        apple.save(os.path.join(out, f"tree_big_{6 + 2 * i}.png"))
        greens.whitewash(apple, 24 if i == 0 else 18).save(os.path.join(out, f"tree_big_{7 + 2 * i}.png"))

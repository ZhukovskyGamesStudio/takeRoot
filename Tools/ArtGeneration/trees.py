"""Деревья двора: берёзы и молодое деревце. Запуск из корня: python Tools/ArtGeneration/trees.py [папка]

Крона складывается из ярусов: нижние позади, верхние нависают и бросают на них тень. Край каждого пятна света
состоит из листьев, как у дерева художника (Assets/Sprites/Furniture/tree.png), оттуда же число тонов."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного

OUT = "Assets/Sprites/Generated/Yard"
BIRCH = "43521c", "56692a", "657c34", "768f42", "87a150"
YOUNG = "3d4f16", "4d6324", "5b752e", "6c8b3d", "7d9d4b"
BARK = "3a3230", "6f6862", "979087", "bcb5a9", "d2cbbe"
WOOD = "32261e", "43352b", "4b3c31", "554639", "604f3f"
SHADOW = (0, 0, 0, 65)
# Лист остриём вниз; остальные — он же с наклоном
LEAVES = [[(1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (1, 4), (2, 4), (1, 5)],
          [(0, 0), (1, 0), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3), (3, 3), (2, 4), (3, 4), (3, 5)],
          [(2, 0), (3, 0), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (0, 3), (1, 3), (2, 3), (0, 4), (1, 4), (0, 5)]]


def color(c, a=255):
    return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


class Tree:
    def __init__(self, width, height, seed, tones, bark, side=5):
        self.w, self.h, self.rnd, self.tones, self.bark, self.side = width, height, random.Random(seed), tones, bark, side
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

    def soften_cuts(self):
        """Отвесная граница двух тонов длиннее листа выглядит заплаткой: перебиваем её листьями."""
        longest = 6
        for x in range(1, self.w - 2):
            start = 0
            for y in range(1, self.h):
                a, b = self.leaf[y, x], self.leaf[y, x + 1]
                if a and b and a != b:
                    continue
                if y - start > longest:
                    for k, yy in enumerate(range(start + 3, y - 1, 4)):
                        left, right = self.leaf[yy, x], self.leaf[yy, x + 1]
                        inside = self.leaf > 0
                        reach = self.rnd.choice((2, 4, 6))
                        if k % 2:
                            for i in range(0, reach, 2):
                                self.stamp(x + 1 + i, yy, left, inside)
                        else:
                            for i in range(0, reach, 2):
                                self.stamp(x - i, yy, right, inside)
                start = y + 1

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
                    shaded = any(get(self.leaf, y - k, x) for k in range(1, 10 + x * 7 % 4))
                    t = self.wood[y, x]
                    px[x, y] = color(self.bark[0 if t < 0 else 1 if edge and self.bark is BARK else 0 if edge else max(1, t - (1 if shaded else 0))])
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
    t.soften_cuts()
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
                 (-0.32, 0.33, 0.42, 0.11, 0.05, 4), (0.24, 0.27, 0.40, 0.10, -0.1, 3), (-0.12, 0.17, 0.36, 0.09, 0.0, 3), (0.10, 0.09, 0.32, 0.085, 0.15, 4), (-0.14, 0.75, 0.25, 0.066, 0.05, 2)),
         leaves=((78, 304), (84, 326), (126, 302), (132, 318), (146, 309), (147, 326), (72, 314)),
         bark=((-8, 36, (4, 6, 5, 3)), (1, 26, (3, 7, 6, 2)), (-11, 16, (5, 9, 9, 7, 8, 4)), (2, 9, (4, 9, 10, 11, 8, 5)), (-13, 3, (6, 9, 7)))),
    dict(seed=11, width=220, height=540, lean=-10, fork=26,
         masses=((-0.52, 0.82, 0.38, 0.10, -0.2, 3), (-0.04, 0.92, 0.36, 0.08, -0.35, 2), (0.46, 0.84, 0.42, 0.105, -0.25, 3), (-0.60, 0.64, 0.34, 0.10, 0.0, 4), (0.58, 0.62, 0.36, 0.11, -0.1, 3),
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
    for y, side, reach in ((186, -1, 38), (178, 1, 40)):
        for i in range(reach):
            for k in range(3 if i < 20 else 2):
                t.wood[int(y - i * 0.95 + k), int(cx + 2 + side * i)] = 1
    for x, y, rx, ry, bright, brightest in ((2, 132, 40, 28, -0.3, 2), (-30, 140, 34, 31, -0.15, 3), (32, 132, 34, 33, -0.2, 3), (-14, 100, 44, 36, 0.0, 3), (24, 80, 38, 36, 0.0, 4), (-6, 48, 36, 36, 0.1, 4)):
        t.clump(cx + x, y, rx, ry, bright, brightest)
    return t.render()


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    images = {f"birch_{i}": birch(**options) for i, options in enumerate(BIRCHES)} | {"tree_young": young(5)}
    for name, im in images.items():
        im.save(os.path.join(out, name + ".png"))

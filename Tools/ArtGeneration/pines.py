"""Сосны двора. Запуск из корня: python Tools/ArtGeneration/pines.py [папка]

Образец — старые сосны во дворах Жуковского: высокий голый ствол, снизу бурая корка, выше рыжая кора. Крона только наверху
и состоит из плоских лап: у каждой ровный тёмный низ, выпуклый светлый верх, между лапами просветы и видны сучья."""
import math
import os
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
from trees import SHADOW, Tree, color

OUT = "Assets/Sprites/Generated/Yard"
NEEDLES = "2b3626", "384731", "46573a", "556843", "667a4e"
ROUGH = "2e2722", "4a3f36", "56493d", "675849", "786857"
RED = "46322a", "634636", "785843", "8c6a50", "9c795c"


def fan(rows):
    return [(x, y) for y, row in enumerate(rows) for x, c in enumerate(row) if c == "#"]


# Пучок хвои: веером вверх и в стороны, книзу сходится
FANS = [fan(rows) for rows in (("  #  # ", "# ## # ", " ##### ", "#######", " ##### ", "  ###  "),
                               (" #  #  ", " # ## #", " ##### ", "#######", " #####  ", "  ##   "),
                               ("#  #  #", " # ## #", " ##### ", " ######", "  ###  "),
                               ("  # #  ", " ## ## ", "###### ", " ######", "  #### "))]


class Pine(Tree):
    def __init__(self, width, height, seed):
        super().__init__(width, height, seed, NEEDLES, ROUGH)
        self.drawn = FANS
        # Просвет меньше этого зарастает
        self.hole = 110
        self.red = np.zeros((height, width), bool)

    def fill_gaps(self):
        """Просветы между лапами остаются: через них видны сучья. Дырочка меньше лапы читается мусором."""
        seen = (self.leaf > 0) | (self.wood != 0)
        for y, x in zip(*np.where(~seen)):
            part, queue = [], [(y, x)]
            while queue:
                a, b = queue.pop()
                if 0 <= a < self.h and 0 <= b < self.w and not seen[a, b]:
                    seen[a, b] = True
                    part.append((a, b))
                    queue += [(a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)]
            if 0 < len(part) < self.hole:
                for a, b in part:
                    self.leaf[a, b] = 1

    def bough(self, x0, y0, x1, y1, wide, sag=0.0):
        """Сук от ствола к лапе: у ствола толще, выгнут вверх."""
        steps = int(max(abs(x1 - x0), abs(y1 - y0)) * 1.5)
        for i in range(steps + 1):
            k = i / steps
            x, y = x0 + (x1 - x0) * k, y0 + (y1 - y0) * k - math.sin(k * math.pi) * sag
            half = max(1.0, wide * (1 - 0.6 * k) / 2)
            for yy in range(int(round(y - half)), int(round(y + half))):
                for xx in range(int(x - 0.5), int(x + 1.5)):
                    if 0 <= yy < self.h and 0 <= xx < self.w and not self.wood[yy, xx]:
                        self.wood[yy, xx] = 3 if yy < y - half * 0.2 else 2
                        self.red[yy, xx] = True

    def stand(self, cx, base, half, bumps):
        """Низ ствола: расходится вогнуто и уходит в землю неровно, у каждого корневого бугра (x, полуширина, ниже на) свой вылет."""
        for y in range(int(base) - 34, int(base) + 16):
            k = min(1.0, max(0.0, (y - base + 34) / 38))
            wide = half * (1 + 0.42 * k ** 2.4)
            for x in range(int(cx - wide * 1.5), int(cx + wide * 1.5)):
                u = (x + 0.5 - cx) / wide
                floor = base + 2 - 5 * abs(u) + max([down * max(0.0, 1 - ((x + 0.5 - cx - at) / size) ** 2) for at, size, down in bumps])
                if abs(u) < 1 and y < floor:
                    self.wood[y, x] = 2 if u < -0.8 or u > 0.35 else 4 if -0.45 < u < 0 else 3
                    if u > 0.75:
                        self.wood[y, x] = 1

    def lay_bark(self, cx, base, red, stretch=2.5, deep=0.62):
        """Корка плитами: у земли крупные, кверху мельче. Плита целиком бурая или рыжая, поэтому переход рваный."""
        seeds, y = [], 0
        while y < self.h:
            size = 0.62 + 0.38 * y / base
            x = self.rnd.randint(0, 8)
            while x < self.w:
                seeds.append((x + self.rnd.uniform(-2, 2), y + self.rnd.uniform(-9, 9) * size))
                x += self.rnd.uniform(8, 12) * size
            y += 7.6 * stretch * size
        sx, sy = np.array(seeds).T
        is_red = np.array([self.rnd.random() > 1 / (1 + math.exp(-(b - red) / 17)) for b in sy])
        is_deep = np.array([self.rnd.random() < deep for _ in sy])
        ys, xs = np.where(self.wood > 0)
        old = self.wood.copy()
        for y, x in zip(ys, xs):
            # Плиты вытянуты вдоль ствола
            away = np.hypot(sx - x, (sy - y) / stretch)
            a, b = np.argpartition(away, 1)[:2]
            if away[b] < away[a]:
                a, b = b, a
            self.red[y, x] = is_red[a] and y < base - 60
            width = 0.75 if y < red - 30 else 1.5
            gap = away[b] - away[a]
            middle = int(min(self.w - 1, max(0, sx[a])))
            tone = old[y, middle] or old[y, x]
            if gap < width and is_deep[a] and (y > red - 30 or is_deep[b] and (x + y) % 3):
                self.wood[y, x] = -1 if y > red - 10 else max(1, old[y, x] - 1)
            elif gap < width + 1.3 and (sx[b] < sx[a] or sy[b] < sy[a] - 6) and y > red - 30:
                self.wood[y, x] = min(4, tone + 1)
            else:
                self.wood[y, x] = tone

    def paw(self, cx, cy, rx, ry, bright=0.0, top=4):
        """Лапа: низ почти ровный, верх горбится двумя-тремя буграми. Под ней тень на том, что ниже."""
        yy, xx = np.mgrid[0:self.h, 0:self.w] + 0.5
        # Бок лапы не отвесный: край ходит волной, иначе соседние стыкуются как наклейки
        xx = xx + 6 * np.sin(yy * 0.31 + cx) + 3.5 * np.sin(yy * 0.83 + cy)
        phase, bumps = self.rnd.uniform(0, 6), self.rnd.choice((1.6, 2.1, 2.6))
        u = (xx - cx) / rx
        crest = np.sqrt(np.clip(1 - u * u, 0, 1)) * (0.8 + 0.2 * np.sin(u * math.pi * bumps + phase))
        floor = np.sqrt(np.clip(1 - np.abs(u) ** 3, 0, 1)) * (0.42 + 0.1 * np.sin(u * 7 + phase))
        v = (yy - cy) / ry
        body = (np.abs(u) < 1) & (v > -crest) & (v < floor)
        under = (np.abs(u) < 0.95) & (v >= floor) & (v < floor + 0.45) & (self.leaf > 1)
        self.leaf[under] -= 1
        depth = (v + crest) / np.maximum(crest + floor, 0.05) + 0.1 * np.sin(xx / 6 + phase) + 0.12 * u + 1.1 * np.clip(np.abs(u) - 0.66, 0, 1) - bright
        level = np.where(depth < 0.24, 4, np.where(depth < 0.52, 3, np.where(depth < 0.8, 2, 1)))
        self.leaf[body] = np.minimum(level, top)[body]

    def hide_stubs(self):
        """Кусок сука, со всех сторон закрытый хвоей, читается обрубком. Тот, что виден в просвете, остаётся."""
        largest, seen = 700, (self.leaf > 0) | (self.wood == 0)
        empty = np.pad((self.leaf == 0) & (self.wood == 0), 1)
        for y, x in zip(*np.where(~seen)):
            part, queue, is_open = [], [(y, x)], False
            while queue:
                a, b = queue.pop()
                if 0 <= a < self.h and 0 <= b < self.w and not seen[a, b]:
                    seen[a, b] = True
                    part.append((a, b))
                    is_open |= bool(empty[a:a + 3, b:b + 3].any())
                    queue += [(a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)]
            if not is_open and 0 < len(part) < largest:
                for a, b in part:
                    self.leaf[a, b] = 1

    def render(self):
        self.fill_gaps()
        self.hide_stubs()
        leaf, out = self.leaf, Image.new("RGBA", (self.w, self.h))
        px, solid = out.load(), (self.leaf > 0) | (self.wood != 0)
        solid = np.pad(solid, 1)
        for y in range(self.h):
            for x in range(self.w):
                near = [solid[y + 1 + b, x + 1 + a] for a, b in ((0, 1), (0, -1), (1, 0), (-1, 0))]
                if leaf[y, x]:
                    px[x, y] = color(NEEDLES[0 if not all(near) else leaf[y, x]])
                elif self.wood[y, x]:
                    tones = RED if self.red[y, x] else ROUGH
                    t = self.wood[y, x]
                    shaded = sum(leaf[max(0, y - reach - x // 2 * 7 % 5):y, x].any() for reach in (7, 22))
                    edge = not all(near[2:]) or not near[0]
                    px[x, y] = color(tones[0 if edge else 1 if t < 0 else max(1, t - shaded)])
                elif self.shadow[y, x]:
                    px[x, y] = SHADOW
        return out


def pine(seed, width, height, trunk, wide, red, boughs, paws, twigs, bumps, shade=96, hole=110):
    """trunk — (x от середины, y, доля ширины) сверху вниз; wide — ширина ствола у земли; red — откуда вниз кора бурая."""
    t = Pine(width, height, seed)
    t.hole = hole
    cx, base = width / 2, height - 48
    t.ground(cx + 5, base - 1, shade)
    t.trunk([(cx + x, y, w * wide) for x, y, w in trunk] + [(cx, base - 34, wide), (cx, base - 20, wide)])
    t.stand(cx, base, wide / 2, bumps)
    t.lay_bark(cx, base, red)
    for x0, y0, x1, y1, w, sag in boughs:
        t.bough(cx + x0, y0, cx + x1, y1, w, sag)
    # Сухие обломки сучьев под кроной
    for x0, y0, x1, y1 in twigs:
        t.bough(cx + x0, y0, cx + x1, y1, 4, 2)
    for x, y, rx, ry, bright, brightest in paws:
        t.paw(cx + x, y, rx * 1.12, ry * 1.4, bright, brightest)
    t.leafed(24)
    return t.render()


PINES = [
    # Прямая, с вершиной зонтом
    dict(seed=5, width=384, height=908, wide=33, red=560,
         trunk=((8, 70, 0.3), (6, 220, 0.5), (3, 420, 0.7), (-2, 600, 0.85), (-3, 760, 0.95)),
         boughs=((5, 150, -80, 118, 9, 6), (5, 170, 92, 140, 9, 6), (4, 282, -112, 246, 11, 10), (4, 266, 118, 258, 10, 12), (3, 392, -92, 352, 11, 8), (3, 402, 74, 374, 10, 8), (2, 468, -62, 446, 9, 6)),
         paws=((-66, 440, 50, 20, -0.25, 2), (66, 374, 52, 26, -0.1, 3), (-86, 350, 72, 30, -0.05, 3), (4, 356, 60, 30, -0.3, 2), (-104, 262, 60, 34, 0.0, 4), (104, 276, 62, 34, 0.0, 3), (-20, 276, 60, 30, -0.25, 2),
               (34, 232, 74, 38, -0.15, 3), (-50, 204, 68, 36, -0.05, 3), (92, 172, 62, 38, 0.05, 4), (-84, 146, 60, 38, 0.05, 4), (6, 134, 76, 42, -0.05, 3), (36, 78, 62, 38, 0.1, 4), (-26, 70, 52, 34, 0.05, 4)),
         twigs=((8, 520, 34, 506), (-10, 566, -36, 556)), bumps=((-15, 9, 7), (5, 8, 11), (19, 6, 5))),
    # Гнутая, крона сбита набок
    dict(seed=12, width=412, height=828, wide=30, red=500,
         trunk=((40, 80, 0.3), (32, 200, 0.5), (10, 340, 0.7), (-8, 480, 0.82), (-10, 620, 0.92)),
         boughs=((34, 190, 122, 150, 9, 8), (30, 214, -44, 176, 10, 8), (22, 280, 138, 256, 11, 12), (14, 336, -92, 290, 11, 10), (4, 404, 84, 366, 9, 8), (-4, 446, -76, 420, 8, 4)),
         paws=((-76, 414, 48, 20, -0.25, 2), (86, 366, 62, 26, -0.1, 3), (-98, 288, 66, 32, 0.0, 4), (6, 312, 74, 38, -0.25, 2), (126, 262, 56, 34, 0.0, 3), (54, 246, 76, 38, -0.15, 3), (-52, 224, 62, 32, -0.1, 3),
               (-30, 188, 66, 38, 0.05, 4), (118, 168, 56, 36, 0.05, 4), (40, 148, 78, 42, -0.05, 3), (70, 88, 66, 40, 0.1, 4), (8, 92, 48, 32, 0.05, 4)),
         twigs=((-18, 528, -44, 522), (2, 492, 11, 488)), bumps=((-9, 8, 10), (13, 9, 7))),
    # Старая, раздвоенная наверху, шире других
    dict(seed=21, width=464, height=968, wide=38, red=610,
         trunk=((-34, 110, 0.28), (-22, 250, 0.45), (-4, 380, 0.72), (0, 560, 0.85), (2, 760, 0.95)),
         boughs=((-2, 392, 52, 250, 18, -6), (52, 256, 66, 120, 12, 0), (-26, 206, -118, 168, 10, 8), (56, 226, 148, 190, 10, 8), (-16, 310, -146, 272, 12, 12), (-2, 440, -106, 404, 12, 10), (2, 482, 92, 444, 11, 8)),
         paws=((92, 440, 64, 26, -0.2, 3), (-104, 402, 72, 28, -0.1, 3), (4, 396, 70, 28, -0.35, 2), (140, 316, 62, 34, 0.0, 3), (-140, 282, 62, 34, 0.0, 4), (62, 300, 76, 36, -0.2, 3), (-56, 286, 76, 36, -0.15, 3), (142, 206, 60, 38, 0.05, 4),
               (-114, 184, 64, 38, 0.05, 4), (18, 226, 76, 40, -0.2, 3), (76, 160, 70, 42, 0.0, 3), (-38, 146, 70, 42, 0.0, 3), (76, 120, 46, 32, 0.05, 4), (-8, 104, 56, 38, 0.0, 3), (-36, 80, 56, 40, 0.1, 4)),
         twigs=((10, 566, 40, 550),), shade=104, hole=400, bumps=((-20, 8, 6), (-4, 9, 11), (17, 10, 8))),
]


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    for number, options in enumerate(PINES):
        pine(**options).save(os.path.join(out, f"pine_{number}.png"))
